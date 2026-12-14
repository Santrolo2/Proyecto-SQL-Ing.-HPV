# Consola ANDISA

En Windows, con .NET 10 y ANDISA instalada, ejecuta desde la raíz del proyecto

```powershell
dotnet run -c Release --project Unidad_VI/ConsolaANDISA -- --sql
```

1. Elige 1 para ODBC Driver 17, 2 para OLE DB (SQLOLEDB) o 3 para SQL Server.
2. Indica servidor, instancia y base de datos. Pulsa Enter tres veces para usar `(localdb)`, `MSSQLLocalDB` y `ANDISA`. Para ODBC con origen configurado, escribe `DSN=nombre` en servidor y deja la instancia vacía.
3. Indica uno de los usuarios y su contraseña de demostración definidos en `Unidad_III/ANDISA_accesos.sql`. El menú muestra la identidad confirmada por SQL Server y aplica los permisos de esa cuenta.

| Opción | Operación |
|---|---|
| 1 | Registrar mantenimiento con unidad y descripción |
| 2 | Cerrar mantenimiento con folio y costo |
| 3 | Registrar renta sin anticipo con cliente, empleado, sucursal, unidad y fechas |
| 4 | Consultar los últimos diez cambios de la bitácora |
| 5 | Consultar el historial de mantenimientos |
| 0 | Desconectar y volver a la selección de conexión |

Para guardar un cambio permanente, escribe S y pulsa Enter en la confirmación. Pulsa solo Enter para cancelarlo. Elige 0 en el menú de conexiones para salir.
