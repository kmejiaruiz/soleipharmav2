@echo off
cd /d "%~dp0"
if "%~1"=="" (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0SwitchApp.ps1"
    pause
) else (
    powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0SwitchApp.ps1" -Target %1 %2 %3
)
