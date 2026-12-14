# Unidad VI: aplicaciones ANDISA

Dos clientes comparten [`Acceso.cs`](Acceso.cs) para conectar por SqlClient, ODBC Driver 17 u OLE DB y consultar los permisos efectivos del usuario SQL:

- [ConsolaANDISA](ConsolaANDISA/README.md): menú interactivo en terminal.
- [AndisaForms](AndisaForms/README.md): interfaz Windows Forms con WebView2.

Ambos requieren la base `ANDISA` y los objetos SQL instalados como indica el [README principal](../README.md). Los tres usuarios de demostración, contraseñas, roles y permisos están definidos sólo en [`ANDISA_accesos.sql`](../Unidad_III/ANDISA_accesos.sql).

La operación de renta se ejecuta en SQL Server mediante `dbo.REGISTRAR_RENTA`; la concurrencia se controla allí, no en el código de las interfaces. Consola y Forms permiten también autenticación de Windows si esa identidad tiene permisos en ANDISA.
