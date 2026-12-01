#!/usr/bin/env bash
# Usage: ./setup.sh [path/to/unity/installs/folder]
#   The folder contains the version folder (e.g. ~/Unity/Hub/Editor).
#   Default: $UNITY_INSTALLS if set, else the usual Unity Hub locations.
set -e
cd "$(dirname "$0")"
git lfs install
git lfs pull

VER="2022.3.62f1"
ROOT="${1:-${UNITY_INSTALLS:-}}"
CANDIDATES=()
if [ -n "$ROOT" ]; then
  CANDIDATES+=("$ROOT/$VER/Editor/Data/Tools/UnityYAMLMerge" "$ROOT/$VER/Unity.app/Contents/Tools/UnityYAMLMerge")
fi
CANDIDATES+=(
  "/Applications/Unity/Hub/Editor/$VER/Unity.app/Contents/Tools/UnityYAMLMerge"
  "$HOME/Unity/Hub/Editor/$VER/Editor/Data/Tools/UnityYAMLMerge"
)
for SM in "${CANDIDATES[@]}"; do
  if [ -x "$SM" ]; then
    git config merge.unityyamlmerge.name "Unity SmartMerge"
    git config merge.unityyamlmerge.driver "'$SM' merge -p %O %B %A %A"
    echo "UnityYAMLMerge configured: $SM"
    exit 0
  fi
done
echo "WARNING: UnityYAMLMerge not found for Unity $VER."
echo "Re-run with your Unity installs folder, e.g.:  ./setup.sh ~/path/to/Editor"
