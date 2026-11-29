output "url" {
  description = "Where the app is served."
  value       = "https://${azurerm_container_app.app.ingress[0].fqdn}"
}

output "container_app_name" {
  description = "The container app's name, for reading its secrets and logs with the Azure CLI."
  value       = azurerm_container_app.app.name
}

output "run_store" {
  description = "Where saved runs are kept."
  value       = var.enable_database ? "PostgreSQL" : "in memory"
}

output "office_password" {
  description = "The office password. Sensitive: shown only with terraform output -raw office_password."
  value       = random_password.office.result
  sensitive   = true
}
