#!/usr/bin/env bash
# Installs the CSM mod DLLs for the native Linux version of Cities: Skylines.
# Usage: ./install.sh            (run from the folder containing the DLLs)
set -euo pipefail
src="$(cd "$(dirname "$0")" && pwd)"
dest="${XDG_DATA_HOME:-$HOME/.local/share}/Colossal Order/Cities_Skylines/Addons/Mods/CSM"
mkdir -p "$dest"
cp -v "$src"/*.dll "$dest"/
echo
echo "Installed to: $dest"
echo "Unsubscribe from the Steam Workshop version of CSM so only one copy is loaded,"
echo "and make sure CitiesHarmony is installed (Steam Workshop)."
