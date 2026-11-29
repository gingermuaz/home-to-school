variable "resource_group_name" {
  description = "The resource group that bootstrap.sh made. Everything here is created in it, and the pipeline can change nothing outside it."
  type        = string
}

variable "image_tag" {
  description = "The image to run: sha-<the full commit hash> as published from main, or a release tag such as v1.2.0. Moving tags are refused, so a deployment always says exactly what it runs."
  type        = string

  validation {
    condition     = can(regex("^(sha-[0-9a-f]{40}|v[0-9]+\\.[0-9]+\\.[0-9]+)$", var.image_tag))
    error_message = "image_tag must be sha-<40-character commit hash> or a release tag such as v1.2.0, not a moving tag like main or latest."
  }
}

variable "image" {
  description = "The image repository, without a tag."
  type        = string
  default     = "ghcr.io/gingermuaz/home-to-school"
}

variable "name" {
  description = "A short name used in every resource's name."
  type        = string
  default     = "home-to-school"

  validation {
    condition     = can(regex("^[a-z][a-z0-9-]{2,19}$", var.name))
    error_message = "name must be 3 to 20 lowercase letters, digits or hyphens, starting with a letter."
  }
}

variable "enable_database" {
  description = "Keep saved runs in an Azure Database for PostgreSQL server. Without it, runs are held in memory and lost whenever the app restarts or scales to zero."
  type        = bool
  default     = false
}

variable "min_replicas" {
  description = "0 lets the app scale to zero when nobody is using it, which costs least but makes the first visit slow. 1 keeps it running."
  type        = number
  default     = 0

  validation {
    condition     = contains([0, 1], var.min_replicas)
    error_message = "min_replicas must be 0 or 1. The app keeps sign-in keys and, without a database, saved runs in memory, so it runs as one copy."
  }
}

variable "cpu" {
  description = "vCPU for the app. The optimiser uses it all while it searches."
  type        = number
  default     = 1
}

variable "memory" {
  description = "Memory for the app. Container Apps pairs it with cpu: 1 vCPU goes with 2Gi."
  type        = string
  default     = "2Gi"
}

variable "log_retention_days" {
  description = "How long the app's logs are kept."
  type        = number
  default     = 30
}

variable "log_daily_quota_gb" {
  description = "A daily cap on log ingestion, so a noisy fault cannot run up a bill."
  type        = number
  default     = 0.5
}

variable "budget_amount" {
  description = "A monthly budget for the resource group, in the subscription's billing currency. Alerts go out at 80% forecast and 100% actual."
  type        = number
  default     = 20
}

variable "budget_alert_email" {
  description = "Where budget alerts go. Leave empty for no budget. Pass it as a variable; never commit it."
  type        = string
  default     = ""
}

variable "tags" {
  description = "Extra tags for every resource."
  type        = map(string)
  default     = {}
}
