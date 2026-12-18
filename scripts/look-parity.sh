#!/usr/bin/env bash
# Measure the two text paths without Windows, Unity or the game.
# The numbers come from LiftoffLyrics.Core and the same reference constants the
# custom shader uses. Writes docs/look-parity.md.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT"
DOTNET="${DOTNET:-dotnet}"

mkdir -p docs
"$DOTNET" run --project src/LiftoffLyrics.LookParity -c Release > docs/look-parity.md
echo "wrote docs/look-parity.md"
