#!/usr/bin/env bash
# Applies the migrations Azure's database is missing, before the release that needs them (DEC-027). Safe to run twice.
# Usage: scripts/migrate.sh    (needs "az login"; each run needs the owner's approval)
set -euo pipefail
cd "$(dirname "$0")/.."

script=$(mktemp)
trap 'rm -f "$script"' EXIT
TakamuraConnectionString="Server=none" dotnet ef migrations script --idempotent --project src/Takamura.Application -o "$script"
SQL_TOKEN=$(az account get-access-token --resource https://database.windows.net/ --query accessToken --output tsv)
export SQL_TOKEN
dotnet run scripts/migrate.cs takamura-database-server takamura-nekota "$script"
