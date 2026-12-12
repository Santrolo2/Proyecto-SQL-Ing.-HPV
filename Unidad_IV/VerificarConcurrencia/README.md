# Verificación de concurrencia

Ejecutar desde la raíz del repositorio con .NET 10 y SQL Server Express LocalDB:

```powershell
dotnet run --project Unidad_IV/VerificarConcurrencia/VerificarConcurrencia.csproj
```

El programa crea una base temporal con el esquema, los disparadores, el procedimiento y los datos de ANDISA. Comprueba una reversión por pago excesivo, dos solicitudes simultáneas de cada vehículo con confirmación y reversión de la primera sesión, y el comportamiento de una transacción externa. Observa la espera `LCK_M_U` entre las dos conexiones y elimina la base temporal al terminar.
