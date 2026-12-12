# Consola ANDISA, Unidad VI

Aplicación de consola en C# para conectarse a ANDISA mediante ODBC, OLE DB o el proveedor nativo de SQL Server. Pide servidor o DSN, instancia, base de datos, usuario y contraseña. Una cuenta vacía utiliza autenticación de Windows. Permite consultar vehículos e insertar un mantenimiento con confirmación. Los errores de conexión y consulta muestran el mensaje original del proveedor.

Requiere Windows, .NET 10, SQL Server LocalDB, ODBC Driver 17 for SQL Server y un proveedor OLE DB. En esta computadora LocalDB se conectó con `SQLOLEDB` a través de su canal de instancia. Para otro servidor se puede escribir `MSOLEDBSQL` cuando el controlador moderno esté instalado.

```powershell
dotnet run --project Unidad_VI/ConsolaANDISA
dotnet run --project Unidad_VI/ConsolaANDISA -- --probar
dotnet run --project Unidad_VI/ConsolaANDISA -- --verificar
```

`--probar` ejecuta un SELECT y un INSERT revertido mediante las tres tecnologías. `--verificar` comprueba los permisos de la Unidad III, la espera entre dos sesiones de la Unidad IV y las rutinas de BANTEC en una copia temporal para la Unidad V. La verificación de la III utiliza las credenciales cifradas que creó `Unidad_III/Instalar-Accesos.ps1`. La de la V lee `BanTec (Metadatos).sql` y `BanTec (Datos).sql` desde Descargas. Esos archivos y las contraseñas quedan fuera de Git.
