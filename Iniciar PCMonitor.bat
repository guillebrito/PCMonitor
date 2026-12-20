@echo off
cd /d "%~dp0"
if not exist "PCMonitor.exe" (
    echo No se encontro PCMonitor.exe en esta carpeta.
    echo Ejecuta el siguiente comando en PowerShell para compilar e iniciar PCMonitor:
    echo   powershell -ExecutionPolicy Bypass -File .\build.ps1 -Run
    pause
    exit /b 1
)
start "" "PCMonitor.exe"
