# ANDISA Forms

Aplicación Windows Forms para ANDISA. [`Program.cs`](Program.cs) aloja WebView2; la interfaz HTML, CSS y JavaScript está en [`web/`](web/). [`Datos.cs`](Datos.cs) ejecuta las operaciones SQL y valida los permisos efectivos antes de cada acción. [`../Acceso.cs`](../Acceso.cs) crea la conexión.

## Requisitos y ejecución

Instala primero ANDISA siguiendo el [README principal](../../README.md). Se necesitan Windows, .NET 10, WebView2 Runtime y acceso a SQL Server LocalDB. Desde la raíz:

```powershell
dotnet run -c Release --project Unidad_VI/AndisaForms
```

También puedes compilar con `dotnet build Unidad_VI/AndisaForms/AndisaForms.csproj -c Release` y abrir `INICIAR-FORMS.cmd`. El lanzador usa el ejecutable `bin/Release/net10.0-windows/AndisaForms.exe`; hay que compilar antes en una copia nueva.

## Inicio de sesión

Selecciona autenticación SQL Server, conectividad `SQL Server · SqlClient`, servidor `(localdb)`, instancia `MSSQLLocalDB` y base `ANDISA`. Escribe uno de los usuarios y la contraseña correspondiente de [`ANDISA_accesos.sql`](../../Unidad_III/ANDISA_accesos.sql). También se puede elegir autenticación de Windows si esa cuenta tiene acceso. ODBC requiere Driver 17; OLE DB usa `SQLOLEDB`.

La aplicación no almacena contraseñas. El formulario se limpia tras enviar el inicio de sesión. Los módulos aparecen según los permisos que devuelve SQL Server: catálogo, operación de renta, flota, reportes, vehículos y bitácora. Los perfiles de demostración tienen acceso limitado; no todos pueden modificar clientes ni ver todos los módulos.

## Funciones

- **Catálogo:** consulta de clientes; altas, cambios y bajas sólo con los permisos correspondientes.
- **Operación:** selección de cliente, empleado, sucursal y vehículo disponible; renta mediante `REGISTRAR_RENTA`, con pago inicial opcional.
- **Flota:** registro, cierre e historial de mantenimientos.
- **Reportes:** filtrado de movimientos y exportación CSV cuando el usuario tiene acceso.
- **Vehículos y bitácora:** consultas de inventario y últimos cambios.

La renta usa el aislamiento y los bloqueos definidos en [`ANDISA_procedural.sql`](../../ANDISA_procedural.sql). El archivo [`Windows.pubxml`](Properties/PublishProfiles/Windows.pubxml) contiene un perfil de publicación `win-x64` dependiente del runtime; no es necesario para ejecutar desde el SDK.
