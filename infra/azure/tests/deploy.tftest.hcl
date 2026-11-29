# Unit tests for the deployment, run with `terraform test`. Azure is mocked, so they need no
# subscription and create nothing: they check what the configuration asks Azure for.

mock_provider "azurerm" {
  mock_data "azurerm_resource_group" {
    defaults = {
      id       = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/rg-home-to-school"
      location = "uksouth"
    }
  }
}

variables {
  resource_group_name = "rg-home-to-school"
  image_tag           = "sha-0123456789abcdef0123456789abcdef01234567"
}

run "the_app_runs_the_tagged_image_as_one_copy_behind_https" {
  command = plan

  assert {
    condition     = azurerm_container_app.app.template[0].container[0].image == "ghcr.io/gingermuaz/home-to-school:sha-0123456789abcdef0123456789abcdef01234567"
    error_message = "The app must run exactly the image tag it was given."
  }

  assert {
    condition     = azurerm_container_app.app.template[0].max_replicas == 1 && azurerm_container_app.app.template[0].min_replicas == 0
    error_message = "The app must run as one copy, scaling to zero by default."
  }

  assert {
    condition     = azurerm_container_app.app.ingress[0].external_enabled && !azurerm_container_app.app.ingress[0].allow_insecure_connections
    error_message = "The app must be public over HTTPS only."
  }

  assert {
    condition     = anytrue([for e in azurerm_container_app.app.template[0].container[0].env : e.name == "ASPNETCORE_FORWARDEDHEADERS_ENABLED" && e.value == "true"])
    error_message = "The app must trust the ingress's forwarded headers, or its sign-in cookie is not marked Secure."
  }
}

run "the_office_password_is_a_secret_not_a_plain_setting" {
  command = plan

  assert {
    condition     = anytrue([for e in azurerm_container_app.app.template[0].container[0].env : e.name == "Auth__OfficePassword" && e.secret_name == "office-password"])
    error_message = "The office password must come from the app's secret."
  }

  assert {
    condition     = alltrue([for e in azurerm_container_app.app.template[0].container[0].env : e.name != "Auth__OfficePassword" || try(length(e.value), 0) == 0])
    error_message = "The office password must never be a plain environment value."
  }
}

run "without_a_database_runs_are_kept_in_memory" {
  command = plan

  assert {
    condition     = length(azurerm_postgresql_flexible_server.db) == 0 && length(azurerm_postgresql_flexible_server_firewall_rule.azure_services) == 0
    error_message = "No database server is made unless one is asked for."
  }

  assert {
    condition     = alltrue([for e in azurerm_container_app.app.template[0].container[0].env : e.name != "ConnectionStrings__Database"])
    error_message = "Without a database the app must not be given a connection string."
  }

  assert {
    condition     = output.run_store == "in memory"
    error_message = "The run store must say where runs are kept."
  }
}

run "with_a_database_the_app_is_given_its_connection_as_a_secret" {
  command = plan

  variables {
    enable_database = true
  }

  assert {
    condition     = length(azurerm_postgresql_flexible_server.db) == 1 && azurerm_postgresql_flexible_server.db[0].sku_name == "B_Standard_B1ms"
    error_message = "One small database server is made when asked for."
  }

  assert {
    condition     = azurerm_postgresql_flexible_server_database.planner[0].name == "planner"
    error_message = "The database is called planner, as the app and docker compose expect."
  }

  assert {
    condition     = anytrue([for e in azurerm_container_app.app.template[0].container[0].env : e.name == "ConnectionStrings__Database" && e.secret_name == "database"])
    error_message = "The connection string must reach the app as a secret."
  }

  assert {
    condition     = output.run_store == "PostgreSQL"
    error_message = "The run store must say where runs are kept."
  }
}

run "a_budget_is_set_only_when_there_is_somewhere_to_send_alerts" {
  command = plan

  variables {
    budget_alert_email = "budget-alerts@example.com"
  }

  assert {
    condition     = length(azurerm_consumption_budget_resource_group.monthly) == 1 && azurerm_consumption_budget_resource_group.monthly[0].amount == 20
    error_message = "A monthly budget is made when an alert address is given."
  }
}

run "no_budget_without_an_address" {
  command = plan

  assert {
    condition     = length(azurerm_consumption_budget_resource_group.monthly) == 0
    error_message = "No budget is made without an alert address."
  }
}

run "a_moving_tag_is_refused" {
  command = plan

  variables {
    image_tag = "main"
  }

  expect_failures = [var.image_tag]
}

run "latest_is_refused_too" {
  command = plan

  variables {
    image_tag = "latest"
  }

  expect_failures = [var.image_tag]
}

run "more_than_one_copy_is_refused" {
  command = plan

  variables {
    min_replicas = 2
  }

  expect_failures = [var.min_replicas]
}
