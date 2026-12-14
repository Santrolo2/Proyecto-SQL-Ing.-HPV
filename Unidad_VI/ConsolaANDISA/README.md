# Consola ANDISA

Cliente de terminal para la base de renta de vehículos ANDISA. Requiere Windows, .NET 10 y la instalación SQL del [README principal](../../README.md). Comparte la conexión y la consulta de permisos de [`Acceso.cs`](../Acceso.cs) con Forms.

## Ejecutar

Desde la raíz del repositorio:

```powershell
dotnet run -c Release --project Unidad_VI/ConsolaANDISA -- --sql
```

También puedes compilar con `dotnet build Unidad_VI/ConsolaANDISA/ConsolaANDISA.csproj -c Release` y abrir `INICIAR-CONSOLA.cmd`. El lanzador usa `bin/Release/net10.0-windows/ConsolaANDISA.exe`; hay que compilar antes en una copia nueva.

Elige conexión `3` (SqlClient) para usarla sin controladores adicionales. Las opciones `1` (ODBC) y `2` (OLE DB) requieren ODBC Driver 17 y `SQLOLEDB`, respectivamente. Acepta los valores predeterminados de servidor `(localdb)`, instancia `MSSQLLocalDB` y base `ANDISA`; indica un usuario SQL y su contraseña del [archivo único de accesos](../../Unidad_III/ANDISA_accesos.sql). Para ODBC con un origen configurado, usa `DSN=nombre` como servidor y deja vacía la instancia.

`--sql` obliga a solicitar una cuenta SQL. Sin ese argumento, en uso interactivo se puede pulsar Enter en el usuario para usar la cuenta actual de Windows, siempre que tenga permisos en ANDISA.

## Menú

El programa muestra sólo las operaciones permitidas para la cuenta conectada:

| Opción | Operación |
|---|---|
| 1 | Registrar mantenimiento con unidad y descripción. |
| 2 | Cerrar un mantenimiento abierto y guardar su costo. |
| 3 | Registrar una renta sin pago inicial. |
| 4 | Consultar los últimos diez cambios de la bitácora. |
| 5 | Consultar el historial de mantenimientos. |
| 0 | Desconectar y volver al selector de conexión. |

Para confirmar una escritura, escribe `S` y pulsa Enter. Pulsar Enter sin `S` cancela el cambio. La renta se realiza mediante `REGISTRAR_RENTA` en SQL Server, donde están la transacción y el control de concurrencia; la consola no modifica contratos directamente.

Si una opción no aparece, revisa el rol de la cuenta en [`ANDISA_accesos.sql`](../../Unidad_III/ANDISA_accesos.sql). Si falta el controlador ODBC o el proveedor OLE DB, elige SqlClient.
