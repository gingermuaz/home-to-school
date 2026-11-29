# The app runs on Azure Container Apps: the image CI publishes, behind Azure's HTTPS ingress,
# as a single copy that can scale to zero. See docs/deploy.md for how it is set up and run.

data "azurerm_resource_group" "app" {
  name = var.resource_group_name
}

# Some names must be unique across Azure, so they carry a suffix that is fixed once made.
resource "random_string" "suffix" {
  length  = 6
  upper   = false
  special = false
}

locals {
  suffix   = random_string.suffix.result
  location = data.azurerm_resource_group.app.location

  tags = merge(
    {
      application = "home-to-school"
      managed-by  = "terraform"
    },
    var.tags,
  )
}

resource "azurerm_log_analytics_workspace" "logs" {
  name                = "log-${var.name}-${local.suffix}"
  location            = local.location
  resource_group_name = data.azurerm_resource_group.app.name
  sku                 = "PerGB2018"
  retention_in_days   = var.log_retention_days
  daily_quota_gb      = var.log_daily_quota_gb
  tags                = local.tags
}

resource "azurerm_container_app_environment" "env" {
  name                       = "cae-${var.name}"
  location                   = local.location
  resource_group_name        = data.azurerm_resource_group.app.name
  logs_destination           = "log-analytics"
  log_analytics_workspace_id = azurerm_log_analytics_workspace.logs.id
  tags                       = local.tags
}

# The office password is made here and handed to the app as a secret. It is never written in
# the repository; read it from the app's secrets (see docs/deploy.md).
resource "random_password" "office" {
  length  = 24
  special = false
}

resource "azurerm_container_app" "app" {
  name                         = "ca-${var.name}"
  container_app_environment_id = azurerm_container_app_environment.env.id
  resource_group_name          = data.azurerm_resource_group.app.name
  revision_mode                = "Single"
  tags                         = local.tags

  secret {
    name  = "office-password"
    value = random_password.office.result
  }

  dynamic "secret" {
    for_each = var.enable_database ? [local.database_connection_string] : []

    content {
      name  = "database"
      value = secret.value
    }
  }

  ingress {
    external_enabled           = true
    target_port                = 8080
    transport                  = "auto"
    allow_insecure_connections = false

    traffic_weight {
      latest_revision = true
      percentage      = 100
    }
  }

  template {
    min_replicas = var.min_replicas
    # One copy only: sign-in keys, and saved runs without a database, are held in memory.
    max_replicas = 1

    container {
      name   = "app"
      image  = "${var.image}:${var.image_tag}"
      cpu    = var.cpu
      memory = var.memory

      env {
        name        = "Auth__OfficePassword"
        secret_name = "office-password"
      }

      # Azure's ingress ends HTTPS and passes the request on over HTTP. This makes the app
      # believe the X-Forwarded-Proto and X-Forwarded-For it adds, so the sign-in cookie is
      # marked Secure and sign-in attempts are counted per visitor, not per ingress.
      env {
        name  = "ASPNETCORE_FORWARDEDHEADERS_ENABLED"
        value = "true"
      }

      dynamic "env" {
        for_each = var.enable_database ? ["database"] : []

        content {
          name        = "ConnectionStrings__Database"
          secret_name = env.value
        }
      }

      liveness_probe {
        transport = "HTTP"
        port      = 8080
        path      = "/healthz"
      }

      readiness_probe {
        transport = "HTTP"
        port      = 8080
        path      = "/healthz"
      }
    }
  }
}

# A monthly budget on the resource group, with alerts, when an address is given for them.
resource "azurerm_consumption_budget_resource_group" "monthly" {
  count = var.budget_alert_email == "" ? 0 : 1

  name              = "budget-${var.name}"
  resource_group_id = data.azurerm_resource_group.app.id
  amount            = var.budget_amount
  time_grain        = "Monthly"

  time_period {
    start_date = formatdate("YYYY-MM-01'T'00:00:00Z", plantimestamp())
  }

  notification {
    enabled        = true
    threshold      = 80
    threshold_type = "Forecasted"
    operator       = "GreaterThan"
    contact_emails = [var.budget_alert_email]
  }

  notification {
    enabled        = true
    threshold      = 100
    threshold_type = "Actual"
    operator       = "GreaterThan"
    contact_emails = [var.budget_alert_email]
  }

  lifecycle {
    # The start date is fixed when the budget is made; a later plan must not move it.
    ignore_changes = [time_period]
  }
}
