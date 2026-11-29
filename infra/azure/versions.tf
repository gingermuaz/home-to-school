terraform {
  required_version = ">= 1.9.0, < 2.0.0"

  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 5.15"
    }
    random = {
      source  = "hashicorp/random"
      version = "~> 3.9"
    }
  }

  # State is kept in the storage account that infra/bootstrap/bootstrap.sh makes. Its names
  # are given at init time (-backend-config), so nothing about the account is written here.
  backend "azurerm" {}
}

provider "azurerm" {
  features {}

  # The pipeline's identity can change one resource group and nothing else, so it cannot
  # register resource providers. bootstrap.sh registers the few this needs, once.
  resource_provider_registrations = "none"
}
