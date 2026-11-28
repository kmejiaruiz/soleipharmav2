@echo off
cd /d "%~dp0"
if exist "bin\Release\net11.0-windows\SoleipharmaWin.exe" (
    start "" "bin\Release\net11.0-windows\SoleipharmaWin.exe"
) else if exist "bin\Debug\net11.0-windows\SoleipharmaWin.exe" (
    start "" "bin\Debug\net11.0-windows\SoleipharmaWin.exe"
) else (
    echo No se encontro el ejecutable.
    pause
)
