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
  (cd src && dotnet tool run dotnet-stryker --config-file ../stryker-config.json \
    --solution Takamura.sln --output "../$out/stryker" ${1:+--since:"$1"})
}

dotnet tool restore
case "${1:-all}" in
  crap) crap ;;
  dry) dry ;;
  mutate) mutate "${2:-}" ;;
  all) crap; dry; mutate ;;
  *) echo "Usage: $0 [crap|dry|mutate]" >&2; exit 2 ;;
esac
