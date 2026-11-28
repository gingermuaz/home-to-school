#!/usr/bin/env bash
# Downloads OpenStreetMap data for a region and pre-processes it for OSRM.
# Run once before starting docker-compose.osrm.yml. Output goes to data/osrm (git-ignored).
#
#   ./scripts/osrm-prepare.sh [region-path-on-geofabrik]
set -euo pipefail

region="${1:-europe/united-kingdom/england/west-midlands}"
image="${OSRM_IMAGE:-ghcr.io/project-osrm/osrm-backend:latest}"
name="$(basename "$region")"
data="$(cd "$(dirname "$0")/.." && pwd)/data/osrm"
mkdir -p "$data"

if [ ! -f "$data/$name-latest.osm.pbf" ]; then
  echo "Downloading $name map data from Geofabrik..."
  curl --fail --location --output "$data/$name-latest.osm.pbf" "https://download.geofabrik.de/$region-latest.osm.pbf"
fi

echo "Extracting the road network (car profile)..."
docker run --rm -t -v "$data:/data" "$image" osrm-extract -p /opt/car.lua "/data/$name-latest.osm.pbf"

echo "Partitioning..."
docker run --rm -t -v "$data:/data" "$image" osrm-partition "/data/$name-latest.osrm"

echo "Customising..."
docker run --rm -t -v "$data:/data" "$image" osrm-customize "/data/$name-latest.osrm"

echo "Done. Start everything with:"
echo "  docker compose -f docker-compose.yml -f docker-compose.osrm.yml up --build"
