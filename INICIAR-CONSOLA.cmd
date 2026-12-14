@echo off
setlocal
cd /d "%~dp0"
dotnet build "Unidad_VI\ANDISA_consola\ANDISA.csproj" -c Release --nologo
if errorlevel 1 (
    echo.
    echo No se pudo compilar la consola. Comprueba que este instalado el SDK de .NET 10.
    pause
    exit /b 1
)
"%~dp0Unidad_VI\ANDISA_consola\bin\Release\net10.0-windows\ANDISA.exe"
if errorlevel 1 (
    echo.
    echo La consola termino con un error.
    pause
)
