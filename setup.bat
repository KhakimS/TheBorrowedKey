@echo off
rem Usage: setup.bat ["path\to\Unity installs folder"]
rem   The folder is the one that contains the version folder (e.g. D:\Unity Installs).
rem   Default: %UNITY_INSTALLS% if set, else C:\Program Files\Unity\Hub\Editor
cd /d "%~dp0"
git lfs install
git lfs pull

set "UNITY_VER=2022.3.62f1"
set "ROOT=%~1"
if "%ROOT%"=="" set "ROOT=%UNITY_INSTALLS%"
if "%ROOT%"=="" set "ROOT=C:\Program Files\Unity\Hub\Editor"
set "SM=%ROOT%\%UNITY_VER%\Editor\Data\Tools\UnityYAMLMerge.exe"

if not exist "%SM%" goto notfound
git config merge.unityyamlmerge.name "Unity SmartMerge"
git config merge.unityyamlmerge.driver "'%SM%' merge -p %%O %%B %%A %%A"
echo UnityYAMLMerge configured: %SM%
goto end

:notfound
echo WARNING: UnityYAMLMerge not found at "%SM%".
echo Re-run with your Unity installs folder, e.g.:  setup.bat "D:\Unity Installs"

:end
echo Done.
pause
