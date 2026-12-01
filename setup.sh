#!/usr/bin/env bash
set -e
cd "$(dirname "$0")"
git lfs install
git lfs pull

VER="2022.3.62f1"
for SM in \
  "/Applications/Unity/Hub/Editor/$VER/Unity.app/Contents/Tools/UnityYAMLMerge" \
  "$HOME/Unity/Hub/Editor/$VER/Editor/Data/Tools/UnityYAMLMerge"; do
  if [ -x "$SM" ]; then
    git config merge.unityyamlmerge.name "Unity SmartMerge"
    git config merge.unityyamlmerge.driver "'$SM' merge -p %O %B %A %A"
    echo "UnityYAMLMerge configured."
    exit 0
  fi
done
echo "WARNING: UnityYAMLMerge not found for Unity $VER. Install it via Unity Hub or edit this script."
