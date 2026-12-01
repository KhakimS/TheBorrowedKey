@echo off
cd /d "%~dp0"
git lfs install
git lfs pull

set "UNITY_VER=2022.3.62f1"
set "SM=C:\Program Files\Unity\Hub\Editor\%UNITY_VER%\Editor\Data\Tools\UnityYAMLMerge.exe"
if exist "%SM%" (
  git config merge.unityyamlmerge.name "Unity SmartMerge"
  git config merge.unityyamlmerge.driver "'%SM%' merge -p %%O %%B %%A %%A"
  echo UnityYAMLMerge configured.
) else (
  echo WARNING: UnityYAMLMerge not found at "%SM%".
  echo Install Unity %UNITY_VER% via Unity Hub, or edit this script with your path.
)
echo Done.
pause
