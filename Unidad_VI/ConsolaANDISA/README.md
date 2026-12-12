# Consola ANDISA

Desde la raíz del proyecto, en Windows con .NET 10 y la base ANDISA instalada, ejecuta

```powershell
dotnet run --project Unidad_VI/ConsolaANDISA
```

Elige 1 para ODBC Driver 17, 2 para OLE DB (SQLOLEDB) o 3 para SQL Server nativo. Presiona Enter para usar LocalDB, MSSQLLocalDB y ANDISA. Deja el usuario y la contraseña vacíos para usar Windows. Si usas un DSN de ODBC, escribe `DSN=nombre` en el campo de servidor.

La consola consulta los vehículos. Escribe `s` para guardar un mantenimiento al completar la unidad y la descripción. Presiona Enter para salir sin registrar nada.
