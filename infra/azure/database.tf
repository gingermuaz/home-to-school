# Optional: an Azure Database for PostgreSQL flexible server for saved runs. The app brings the
# schema up to date itself when it starts (SchemaMigrator), so nothing here creates tables.

resource "random_password" "database" {
  count = var.enable_database ? 1 : 0

  length  = 32
  special = false
}

resource "azurerm_postgresql_flexible_server" "db" {
  count = var.enable_database ? 1 : 0

  name                          = "psql-${var.name}-${local.suffix}"
  resource_group_name           = data.azurerm_resource_group.app.name
  location                      = local.location
  version                       = "17"
  sku_name                      = "B_Standard_B1ms"
  storage_mb                    = 32768
  backup_retention_days         = 7
  geo_redundant_backup_enabled  = false
  public_network_access_enabled = true
  administrator_login           = local.database_user
  administrator_password        = random_password.database[0].result
  tags                          = local.tags

  lifecycle {
    # Azure picks an availability zone when the server is made; it must not be moved later.
    ignore_changes = [zone]
  }
}

resource "azurerm_postgresql_flexible_server_database" "planner" {
  count = var.enable_database ? 1 : 0

  name      = local.database_name
  server_id = azurerm_postgresql_flexible_server.db[0].id
  charset   = "UTF8"
  collation = "en_US.utf8"
}

# Container Apps on the consumption plan has no fixed outbound address, so the server lets in
# connections from Azure services and nothing else. TLS is required and the certificate is
# checked (VerifyFull). A private network would close this further; see docs/decisions.
resource "azurerm_postgresql_flexible_server_firewall_rule" "azure_services" {
  count = var.enable_database ? 1 : 0

  name             = "allow-azure-services"
  server_id        = azurerm_postgresql_flexible_server.db[0].id
  start_ip_address = "0.0.0.0"
  end_ip_address   = "0.0.0.0"
}

locals {
  database_name = "planner"
  database_user = "planner"

  database_connection_string = var.enable_database ? join(";", [
    "Host=${azurerm_postgresql_flexible_server.db[0].fqdn}",
    "Database=${local.database_name}",
    "Username=${local.database_user}",
    "Password=${random_password.database[0].result}",
    "SSL Mode=VerifyFull",
  ]) : null
}
