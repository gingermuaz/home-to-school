# Deploying to Azure

Home to School runs on [Azure Container Apps](https://learn.microsoft.com/azure/container-apps/overview): the same container image CI tests, behind Azure's HTTPS front door, as a single copy that can scale to zero. Terraform in `infra/azure` describes it. A GitHub Actions workflow deploys every commit that passes CI on `main`.

Nothing is deployed until you do the one-off set-up below. Until then, the Deploy workflow skips itself.

## What gets made

| Made by | What | Why |
| --- | --- | --- |
| `infra/bootstrap/bootstrap.sh`, once | Resource group `rg-home-to-school` | Everything the app needs goes in here, and the pipeline can change nothing outside it. |
| | Resource group `rg-home-to-school-state` with a storage account | Terraform's state. Versioned, kept for 14 days after deletion, no shared keys and no public access. |
| | Managed identity `id-home-to-school-deploy` | What GitHub Actions signs in as. It trusts only this repository's `production` environment, through OpenID Connect, so no password or key is stored in GitHub. It is a Contributor on the app's resource group and can read and write the state container. That is all. |
| Terraform, on every deploy | Container Apps environment and app `ca-home-to-school` | One copy (0 or 1 running), 1 vCPU and 2 GiB, HTTPS only, health checks on `/healthz`. |
| | Log Analytics workspace | The app's logs, kept 30 days, with a 0.5 GB daily cap so a fault cannot run up a bill. |
| | PostgreSQL flexible server, if `ENABLE_DATABASE` is `true` | Saved runs that outlive a restart. The smallest burstable size, TLS required and its certificate checked. |
| | A monthly budget, if `BUDGET_ALERT_EMAIL` is set | Emails at 80% of the forecast and 100% of the actual spend. |

## How a change reaches production

```mermaid
flowchart LR
  pr[Pull request] --> ci[CI: tests, image build and smoke test, image and config scans, Terraform checks]
  pr --> codeql[CodeQL]
  ci --> merge[Merge to main]
  merge --> publish["Publish image<br/>ghcr.io/…:sha-&lt;commit&gt;<br/>with SBOM and provenance"]
  publish --> deploy["Deploy: sign in to Azure (OIDC),<br/>terraform plan and apply"]
  deploy --> smoke[Smoke test the live app]
```

- A pull request is never given the right to publish an image or touch Azure.
- Images are tagged by the full commit hash (`sha-…`) or by release (`v1.2.0`). Terraform refuses a moving tag such as `main` or `latest`, so a deployment always records exactly what it runs.
- If you add yourself as a required reviewer on the `production` environment, each deployment waits for your approval.

## One-off set-up

You need an Azure subscription in which you are an Owner, and the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli). Azure Cloud Shell has both the CLI and git.

1. **Run the bootstrap script** from a clone of the repository, signed in to the right subscription:

   ```
   az login
   az account set --subscription "<your subscription name or id>"
   ./infra/bootstrap/bootstrap.sh
   ```

   It is safe to run again. It ends by printing six repository variables.

2. **Create the `production` environment** in GitHub: Settings, Environments, New environment, named `production`. Under deployment branches, allow `main` only. Add yourself as a required reviewer if you want to approve each deployment.

3. **Set the repository variables** it printed: Settings, Secrets and variables, Actions, Variables. None of them is a secret. They name things, and only a job in this repository's `production` environment can sign in with them. The script also prints the `gh variable set` commands. Optional variables:

   | Variable | Effect |
   | --- | --- |
   | `ENABLE_DATABASE` | `true` keeps saved runs in PostgreSQL. Without it they are lost when the app restarts or scales to zero. |
   | `MIN_REPLICAS` | `1` keeps the app running so the first visit is fast. The default, `0`, costs least. |
   | `BUDGET_ALERT_EMAIL` | Where budget alerts go. Set it as a variable, never in a file in the repository. |

4. **Check the image is public.** The first push to `main` after this change publishes `ghcr.io/gingermuaz/home-to-school`. Azure pulls the image without credentials, so it must be public. Open the package (Your profile, Packages, home-to-school). If it says Private, open Package settings and change its visibility to Public. The code is public already, and the image adds nothing that is not in the repository.

5. **Deploy.** Either push to `main`, or open Actions, choose Deploy, then Run workflow. The run shows the app's address. The `production` environment records it too.

6. **Sign in** as `office`. The password was made by Terraform and given to the app as a secret, and it is written nowhere else. Read it with:

   ```
   az containerapp secret show --name ca-home-to-school --resource-group rg-home-to-school \
     --secret-name office-password --query value --output tsv
   ```

## Day to day

- **Every merge to `main` deploys**, once CI has passed and, if you set it up, once you approve.
- **Roll back** by running the Deploy workflow by hand with an earlier image tag, such as `sha-<an earlier commit on main>`.
- **Release** with a tag: `git tag v1.0.0` then `git push origin v1.0.0`. CI publishes `:v1.0.0`, which can then be deployed by hand.
- **Logs:** `az containerapp logs show --name ca-home-to-school --resource-group rg-home-to-school --follow`, or the Log Analytics workspace in the portal.
- **Running Terraform from your own machine:** `az login`, set `ARM_SUBSCRIPTION_ID`, then run `terraform init` with the same `-backend-config` values the workflow uses. Your own account needs the Storage Blob Data Contributor role on the state container, because bootstrap gives that role to the pipeline only. Copy `terraform.tfvars.example` to `terraform.tfvars` for the variables. Git ignores that file.

## Costs

Check current prices for UK South in the [Azure pricing calculator](https://azure.microsoft.com/en-gb/pricing/calculator/). In outline:

- **Container Apps** on the consumption plan is billed for the seconds the app is running, with a monthly free allowance. At `MIN_REPLICAS=0` an idle app costs next to nothing, and planning a day uses a few seconds of CPU.
- **Log Analytics** is capped at 0.5 GB a day.
- **The database server** is billed for every hour it exists, whether or not anyone uses it. It is the main cost, so leave it off unless saved runs need to last.
- **Set `BUDGET_ALERT_EMAIL`** so a surprise is an email rather than a bill.

## Limits, and what would come next

- **Signing in again after each deployment.** The app keeps its sign-in keys in memory, so a new revision signs the office out. Keeping the keys in the database or in Blob Storage would fix this. It is on the roadmap.
- **One copy.** The app runs at most one replica for the same reason, and because without a database saved runs live in memory.
- **Straight-line travel times.** There is no OSRM server in Azure, so times are estimates, and the app says so.
- **Database network.** Container Apps on the consumption plan has no fixed outbound address, so the database accepts connections from Azure services and needs TLS with a checked certificate. Putting the app and the database on a private network would close that further, at extra cost.
- **Passwords in state.** The office and database passwords are made by Terraform, so they are in its state. That state is reachable only with an Entra ID role, and it is versioned. Signing in to PostgreSQL with the app's managed identity would remove the database password altogether.
- **One environment.** There is no staging copy. The smoke test after each deployment, and a rollback by tag, are the safety net.

## Tearing it down

```
az group delete --name rg-home-to-school          # the app, its logs and the database
az group delete --name rg-home-to-school-state    # Terraform's state and the deploy identity
```

Then delete the repository variables, or the Deploy workflow will fail when it next runs.
