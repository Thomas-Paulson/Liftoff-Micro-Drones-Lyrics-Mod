#!/usr/bin/env bash
# Measure reference placement against the mod without Windows, Unity or the game.
# Runs the shared SurfaceSearch against a headless wall/floor/open-air scene and
# writes docs/placement-parity.md.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"
DOTNET="${DOTNET:-dotnet}"

mkdir -p docs
"$DOTNET" run --project src/LiftoffLyrics.PlacementParity -c Release > docs/placement-parity.md
echo "wrote docs/placement-parity.md"
