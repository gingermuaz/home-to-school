#!/usr/bin/env bash
# One-off set-up for deploying Home to School to Azure, run once by the subscription's owner.
#
# It makes what Terraform should not be trusted to make for itself: the resource group the app
# lives in, a storage account for Terraform's state, and an identity that GitHub Actions can
# sign in as without any stored password (OpenID Connect). That identity may change the app's
# resource group and its own state file, and nothing else in the subscription.
#
# Run it from a shell where the Azure CLI is signed in to the right subscription (az login,
# then az account set --subscription <id>). It is safe to run again: everything it makes is
# looked for first. At the end it prints the GitHub variables to set (see docs/deploy.md).
#
# Settings, all optional, as environment variables:
#   GITHUB_REPOSITORY   owner/name of the repository that deploys   (gingermuaz/home-to-school)
#   LOCATION            Azure region                                (uksouth)
#   APP_RESOURCE_GROUP  where the app's resources go                (rg-home-to-school)
#   STATE_RESOURCE_GROUP where the state and the identity go        (rg-home-to-school-state)

set -euo pipefail

repository="${GITHUB_REPOSITORY:-gingermuaz/home-to-school}"
location="${LOCATION:-uksouth}"
app_group="${APP_RESOURCE_GROUP:-rg-home-to-school}"
state_group="${STATE_RESOURCE_GROUP:-rg-home-to-school-state}"
identity_name="id-home-to-school-deploy"
container="tfstate"

subscription_id="$(az account show --query id --output tsv)"
tenant_id="$(az account show --query tenantId --output tsv)"
# Storage account names are global, so this one is made unique to the subscription.
state_account="${STATE_STORAGE_ACCOUNT:-sthts$(printf '%s' "$subscription_id" | tr -d '-' | cut -c1-10)}"

echo "Subscription: $(az account show --query name --output tsv) ($subscription_id)"
echo "Repository:   $repository"
echo

echo "Registering the resource providers the app needs (this can take a few minutes the first time)."
for namespace in Microsoft.App Microsoft.OperationalInsights Microsoft.DBforPostgreSQL Microsoft.Consumption Microsoft.Storage Microsoft.ManagedIdentity; do
  az provider register --namespace "$namespace" --wait --output none
done

echo "Making the resource groups."
az group create --name "$app_group" --location "$location" --output none
az group create --name "$state_group" --location "$location" --output none

echo "Making the storage account for Terraform's state."
if ! az storage account show --name "$state_account" --resource-group "$state_group" --output none 2>/dev/null; then
  # No shared keys and no public blobs: the pipeline reaches the state with its Entra ID identity.
  az storage account create \
    --name "$state_account" \
    --resource-group "$state_group" \
    --location "$location" \
    --sku Standard_LRS \
    --kind StorageV2 \
    --min-tls-version TLS1_2 \
    --allow-blob-public-access false \
    --allow-shared-key-access false \
    --output none
fi
# Versions and soft delete, so a damaged state file can be got back.
az storage account blob-service-properties update \
  --account-name "$state_account" \
  --resource-group "$state_group" \
  --enable-versioning true \
  --enable-delete-retention true \
  --delete-retention-days 14 \
  --output none
# Made through Azure Resource Manager, so no data-plane role is needed to make it.
az storage container-rm create \
  --storage-account "$state_account" \
  --resource-group "$state_group" \
  --name "$container" \
  --output none

echo "Making the identity GitHub Actions deploys as."
az identity create --name "$identity_name" --resource-group "$state_group" --location "$location" --output none
client_id="$(az identity show --name "$identity_name" --resource-group "$state_group" --query clientId --output tsv)"
principal_id="$(az identity show --name "$identity_name" --resource-group "$state_group" --query principalId --output tsv)"

# Only a job running in the repository's "production" environment can sign in as it.
if ! az identity federated-credential show --name github-production --identity-name "$identity_name" --resource-group "$state_group" --output none 2>/dev/null; then
  az identity federated-credential create \
    --name github-production \
    --identity-name "$identity_name" \
    --resource-group "$state_group" \
    --issuer "https://token.actions.githubusercontent.com" \
    --subject "repo:${repository}:environment:production" \
    --audiences "api://AzureADTokenExchange" \
    --output none
fi

echo "Giving it Contributor on the app's resource group, and access to its state file's container."
app_group_id="$(az group show --name "$app_group" --query id --output tsv)"
state_container_id="$(az storage account show --name "$state_account" --resource-group "$state_group" --query id --output tsv)/blobServices/default/containers/${container}"

assign() {
  local role="$1" scope="$2"
  if [ -z "$(az role assignment list --assignee "$principal_id" --role "$role" --scope "$scope" --query '[0].id' --output tsv)" ]; then
    az role assignment create \
      --assignee-object-id "$principal_id" \
      --assignee-principal-type ServicePrincipal \
      --role "$role" \
      --scope "$scope" \
      --output none
  fi
}
assign "Contributor" "$app_group_id"
assign "Storage Blob Data Contributor" "$state_container_id"

cat <<VARIABLES

Done. Set these as repository variables in GitHub (Settings, Secrets and variables, Actions,
Variables). None of them is a secret: they name things, and only the "production"
environment of ${repository} can sign in with them.

  AZURE_CLIENT_ID           ${client_id}
  AZURE_TENANT_ID           ${tenant_id}
  AZURE_SUBSCRIPTION_ID     ${subscription_id}
  AZURE_RESOURCE_GROUP      ${app_group}
  TF_STATE_RESOURCE_GROUP   ${state_group}
  TF_STATE_STORAGE_ACCOUNT  ${state_account}

Or, with the GitHub CLI:

  gh variable set AZURE_CLIENT_ID --body ${client_id} --repo ${repository}
  gh variable set AZURE_TENANT_ID --body ${tenant_id} --repo ${repository}
  gh variable set AZURE_SUBSCRIPTION_ID --body ${subscription_id} --repo ${repository}
  gh variable set AZURE_RESOURCE_GROUP --body ${app_group} --repo ${repository}
  gh variable set TF_STATE_RESOURCE_GROUP --body ${state_group} --repo ${repository}
  gh variable set TF_STATE_STORAGE_ACCOUNT --body ${state_account} --repo ${repository}
VARIABLES
