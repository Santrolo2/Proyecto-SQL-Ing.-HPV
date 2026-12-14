# Proyecto SQL: ANDISA y prácticas por unidad

ANDISA es un sistema de renta de vehículos con base de datos SQL Server, una aplicación de consola y una aplicación Windows Forms. El repositorio también conserva prácticas independientes de BANTEC para las unidades IV y V. BANTEC no se instala ni se ejecuta para usar ANDISA.

## Contenido

| Ruta | Función |
|---|---|
| `ANDISA_tablas.sql` | Crea la base ANDISA y sus tablas. |
| `ANDISA_inserts.sql` | Carga sucursales, categorías, empleados, clientes, vehículos y su estado inicial. |
| `ANDISA_vistas.sql` | Crea `vcontratos` y `REPOMOVCONTRATO`. |
| `ANDISA_procedural.sql` | Crea `REGISTRAR_RENTA`, con transacción y control de concurrencia. |
| `ANDISA_triggers.sql` | Valida datos y actualiza estado, saldos y bitácora. |
| `ANDISA_datos_adicionales.sql` | Añade datos ficticios relacionados para explorar la aplicación. |
| [Unidad_III](Unidad_III/README.md) | Logins, usuarios, roles y permisos de ANDISA. |
| [Unidad_IV](Unidad_IV/README.md) | Ejemplos manuales de transacciones en BANTEC. |
| [Unidad_V](Unidad_V/README.md) | Procedimientos y trigger de BANTEC; requiere archivos de clase externos. |
| [Unidad_VI](Unidad_VI/README.md) | Aplicaciones de consola y Windows Forms para ANDISA. |

## Requisitos de ANDISA

- Windows, SQL Server Express LocalDB con la instancia `MSSQLLocalDB` y `sqlcmd`.
- .NET SDK 10 para compilar; .NET Desktop Runtime 10 para ejecutar los binarios.
- WebView2 Runtime para Windows Forms.
- ODBC Driver 17 for SQL Server si se elige ODBC. La opción OLE DB usa el proveedor de Windows `SQLOLEDB`. También se puede elegir SqlClient, incluido como paquete NuGet.

Los comandos siguientes se ejecutan desde la raíz del repositorio en PowerShell. Se necesita una cuenta de Windows con permisos para crear la base y administrar logins en la instancia LocalDB.

## Instalación de ANDISA

Ejecuta los archivos en este orden. `-b` detiene `sqlcmd` ante errores; `-f 65001` lee los archivos UTF-8.

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -f 65001 -i ANDISA_tablas.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -d ANDISA -E -b -f 65001 -i ANDISA_inserts.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -d ANDISA -E -b -f 65001 -i ANDISA_vistas.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -d ANDISA -E -b -f 65001 -i ANDISA_procedural.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -d ANDISA -E -b -f 65001 -i ANDISA_triggers.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -f 65001 -i Unidad_III\ANDISA_accesos.sql
```

El primer archivo crea la base; los siguientes cuatro crean sus datos y objetos. El último configura los tres perfiles SQL. `ANDISA_tablas.sql` y `ANDISA_inserts.sql` son de instalación inicial: no los ejecutes de nuevo sobre una base ya poblada, pues las tablas o las claves existentes causarían errores. El archivo de accesos sí se puede reaplicar; también restablece las contraseñas de demostración definidas allí.

Comprueba la instalación con:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -d ANDISA -E -b -Q "SELECT COUNT(*) AS vehiculos_disponibles FROM dbo.vehiculo_estado WHERE estatus='D';"
```

Una instalación nueva contiene tres vehículos disponibles.

### Datos ficticios adicionales

Después de instalar el procedimiento y los triggers, ejecuta:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -d ANDISA -E -b -f 65001 -i ANDISA_datos_adicionales.sql
```

El script añade cinco sucursales, categorías, empleados, clientes y vehículos. También crea cinco rentas históricas liquidadas con diez movimientos (un cargo y un pago por renta), cinco devoluciones y cinco mantenimientos. Los triggers generan diez registros de bitácora; los cinco vehículos nuevos quedan disponibles y sin saldo pendiente. En una instalación nueva, el resultado es ocho sucursales, ocho categorías, siete empleados, ocho clientes y ocho vehículos. El script comprueba sus identificadores antes de insertar y se puede ejecutar de nuevo sin duplicar esos ejemplos. Ejecuta este paso una sola vez si sólo quieres los datos iniciales más los ejemplos.

## Ejecutar las aplicaciones

```powershell
dotnet build Unidad_VI/ConsolaANDISA/ConsolaANDISA.csproj -c Release
dotnet build Unidad_VI/AndisaForms/AndisaForms.csproj -c Release
```

En Windows, abre `INICIAR-CONSOLA.cmd` o `INICIAR-FORMS.cmd` desde la raíz después de compilar. Para ejecutar directamente desde el SDK:

```powershell
dotnet run -c Release --project Unidad_VI/ConsolaANDISA -- --sql
dotnet run -c Release --project Unidad_VI/AndisaForms
```

Elige `(localdb)`, instancia `MSSQLLocalDB` y base `ANDISA`. Usa un usuario y su contraseña de demostración de [ANDISA_accesos.sql](Unidad_III/ANDISA_accesos.sql); las contraseñas no se guardan en la aplicación. Los permisos determinan los módulos disponibles.

## Concurrencia y alcance

`REGISTRAR_RENTA` usa `REPEATABLE READ`, una transacción y `UPDLOCK` al consultar el estado del vehículo. Dos solicitudes para el mismo vehículo se ordenan antes de crear un contrato; la segunda comprueba el estado después de la primera. Los triggers actualizan el estado y saldo dentro de la operación. Consulta [ANDISA_procedural.sql](ANDISA_procedural.sql) para la implementación.

Las unidades IV y V son material de BANTEC y no son dependencias de las aplicaciones ANDISA. Los verificadores automatizados y scripts de pruebas se retiraron del repositorio; los ejemplos manuales de la unidad IV permanecen.

## Uso de las credenciales

Las claves del archivo de accesos son públicas y están destinadas sólo a esta práctica local. Si se usa otra instancia o datos reales, reemplázalas y configura permisos adecuados antes de exponer SQL Server.
