#!/usr/bin/env bash
# Run from Grid after a Release build. Use a fresh directory, e.g. bash benchmarks.sh results.
set -euo pipefail
export DOTNET_TieredCompilation=0
destination="${1:?Choose a new directory for results}"
mkdir -- "$destination"
dll=bin/Release/net10.0/Grid.dll
dotnet "$dll" bench 352 404 5000 7 > "$destination/published.json"
dotnet "$dll" bench 16 2 5000 7 > "$destination/multiple.json"
dotnet "$dll" bench 4477 -1591 5024 7 > "$destination/below.json"
dotnet "$dll" bench 4477 -1591 5025 7 > "$destination/at.json"
dotnet "$dll" bench -1375 3460 6086 7 > "$destination/reflected.json"
