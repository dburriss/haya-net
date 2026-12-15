#!/bin/bash
# Regenerates describe/ from real code: the C# organisation in evals/sample-data (nine systems, 50 apps). Each system's
# solution holds all its apps, so one `haya describe` per system writes that system's file, with measured code metrics
# (lines, cyclomatic and cognitive complexity). The files in describe/ are generated output: never edit them by hand,
# change the code under evals/sample-data (or this script) and run this again.
#
#   ./generate-describe.sh            # builds Haya.Tool, then rewrites describe/*
#   ./generate-describe.sh --no-build # uses the existing build
#
# A collaborator that names a responsibility of an app in another system gets a warning per file ("which no app has"): the
# link resolves once the files are merged, so the warning is dropped here.
#
# Each team picks its own format (yaml or json) and detail; the table below is that choice. Ordering, Billing and Catalog
# publish `--detail members` (the classes inside the apps, with their dependencies); the others publish apps detail.
set -euo pipefail
cd "$(dirname "$0")"

SAMPLE=../../evals/sample-data
TOOL=../../src/Haya.Tool/bin/Debug/net10.0/Haya.Tool.dll

if [ "${1:-}" != "--no-build" ]; then
  dotnet build ../../src/Haya.Tool --nologo -v q
fi

#        system         format  detail
TABLE="
  Analytics      yaml  apps
  Billing        yaml  members
  Catalog        json  members
  Identity       yaml  apps
  Notifications  json  apps
  Ordering       yaml  members
  Shipping       json  apps
  Storefront     json  apps
  Warehouse      yaml  apps
"

mkdir -p describe
# A removed system must not leave a stale file behind.
rm -f describe/*.yaml describe/*.json

echo "$TABLE" | while read -r system format detail; do
  [ -z "$system" ] && continue
  lower=$(echo "$system" | tr '[:upper:]' '[:lower:]')
  # Run from the repository root so componentSource paths are `evals/sample-data/<System>/...` as the tests expect.
  (cd ../.. && dotnet "examples/org-explorer/$TOOL" describe --metrics -d "$detail" -f "$format" \
      -o "examples/org-explorer/describe/$lower.$format" "evals/sample-data/$system/$system.sln" > /dev/null) \
    2> >(grep -v "which no app has" >&2 || true)
  echo "describe/$lower.$format ($detail)"
done
