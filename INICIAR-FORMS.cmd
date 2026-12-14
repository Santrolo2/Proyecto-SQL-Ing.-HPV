@echo off
setlocal
cd /d "%~dp0"
dotnet build "Unidad_VI\AndisaForms\AndisaForms.csproj" -c Release --nologo
if errorlevel 1 (
    echo.
    echo No se pudo compilar Forms. Comprueba que este instalado el SDK de .NET 10.
    pause
    exit /b 1
)
start "" "%~dp0Unidad_VI\AndisaForms\bin\Release\net10.0-windows\AndisaForms.exe"
