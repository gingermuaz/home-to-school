<#
.SYNOPSIS
    Downloads OpenStreetMap data for a region and pre-processes it for OSRM.

.DESCRIPTION
    Run once before starting docker-compose.osrm.yml. Needs Docker Desktop running.
    The West Midlands download is roughly 100 MB and processing takes a few minutes.
    Output goes to data/osrm, which is git-ignored.

.EXAMPLE
    ./scripts/osrm-prepare.ps1
#>
param(
    # Path on download.geofabrik.de, without "-latest.osm.pbf". Browse https://download.geofabrik.de to find others.
    [string]$Region = "europe/united-kingdom/england/west-midlands",
    [string]$Image = "ghcr.io/project-osrm/osrm-backend:latest"
)

$ErrorActionPreference = "Stop"

$name = Split-Path $Region -Leaf
$data = Join-Path (Split-Path $PSScriptRoot -Parent) "data/osrm"
New-Item -ItemType Directory -Force -Path $data | Out-Null
$data = (Resolve-Path $data).Path
$pbf = Join-Path $data "$name-latest.osm.pbf"

if (-not (Test-Path $pbf)) {
    Write-Host "Downloading $name map data from Geofabrik..."
    Invoke-WebRequest -Uri "https://download.geofabrik.de/$Region-latest.osm.pbf" -OutFile $pbf
}

function Invoke-Osrm([string[]]$Arguments) {
    docker run --rm -t -v "${data}:/data" $Image @Arguments
    if ($LASTEXITCODE -ne 0) { throw "OSRM step failed: $($Arguments -join ' ')" }
}

Write-Host "Extracting the road network (car profile)..."
Invoke-Osrm @("osrm-extract", "-p", "/opt/car.lua", "/data/$name-latest.osm.pbf")

Write-Host "Partitioning..."
Invoke-Osrm @("osrm-partition", "/data/$name-latest.osrm")

Write-Host "Customising..."
Invoke-Osrm @("osrm-customize", "/data/$name-latest.osrm")

Write-Host "Done. Start everything with:"
Write-Host "  docker compose -f docker-compose.yml -f docker-compose.osrm.yml up --build"
