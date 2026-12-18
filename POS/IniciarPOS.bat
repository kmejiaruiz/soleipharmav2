@echo off
cd /d "%~dp0"
if exist "bin\Release\net11.0-windows\SoleipharmaPOS.exe" (
    start "" "bin\Release\net11.0-windows\SoleipharmaPOS.exe"
) else if exist "bin\Debug\net11.0-windows\SoleipharmaPOS.exe" (
    start "" "bin\Debug\net11.0-windows\SoleipharmaPOS.exe"
) else (
    echo No se encontro el ejecutable SoleipharmaPOS.exe.
    pause
)
