@echo off
chcp 65001 >nul
title Setup DID3DISO (Revit 2026)
cd /d "%~dp0"
echo.
echo   DID3DISO - Revit 2026
echo   ---------------------
echo   [1] Install / update
echo   [2] Uninstall
echo   [3] Exit
echo.
set /p pilih="Choose 1/2/3 then press Enter: "
if "%pilih%"=="1" powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install-DID3DISO.ps1"
if "%pilih%"=="2" powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install-DID3DISO.ps1" -Uninstall
echo.
pause
