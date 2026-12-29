#!/usr/bin/env bash
# Quality gates (NFR-TEST-06): the .NET equivalents of ub-mode's crapper, dryer and mutator.
# Usage: scripts/quality.sh [crap|dry|mutate]   (no argument runs all three)
#        scripts/quality.sh mutate <commit>     (mutates only what changed since that commit; the whole code takes hours)
# Docker must be running: the API tests start SQL Server with Testcontainers.
set -euo pipefail
cd "$(dirname "$0")/.."
out=artifacts/quality

crap() {
  rm -rf artifacts/coverage "$out/coverage"
  # One project at a time (-m:1): each starts its own SQL Server, and two at once can run Docker out of memory.
  dotnet test src/Takamura.sln -m:1 --settings src/coverlet.runsettings \
    --collect:"XPlat Code Coverage" --results-directory artifacts/coverage
  dotnet tool run reportgenerator -reports:"artifacts/coverage/**/coverage.cobertura.xml" \
    -targetdir:"$out/coverage" -reporttypes:"Cobertura;Html;TextSummary"
  python3 scripts/crap.py "$out/coverage/Cobertura.xml" 10
}

dry() {
  npx --yes jscpd@4 --silent
  echo "jscpd: no clones (min 50 tokens)"
}

mutate() {
  local only=()
  if [ -n "${1:-}" ]; then
    # Stryker's own --since tests the whole code whenever a shared test file changes, so it gets the changed files instead.
    local files file
    files=$(git diff --name-only --diff-filter=d "$1" HEAD -- 'src/Takamura.API/*.cs' 'src/Takamura.Application/*.cs' ':!*/Migrations/*')
    if [ -z "$files" ]; then echo "mutate: no code changed since $1"; return; fi
    while IFS= read -r file; do only+=(--mutate "**/$(cut -d/ -f3- <<<"$file")"); done <<<"$files"
  fi
  (cd src && dotnet tool run dotnet-stryker --config-file ../stryker-config.json \
    --solution Takamura.sln --output "../$out/stryker" ${only[@]+"${only[@]}"})
}

dotnet tool restore
case "${1:-all}" in
  crap) crap ;;
  dry) dry ;;
  mutate) mutate "${2:-}" ;;
  all) crap; dry; mutate ;;
  *) echo "Usage: $0 [crap|dry|mutate]" >&2; exit 2 ;;
esac
