# ANDISA

Sistema de renta de vehículos con SQL Server, consola .NET 10 y Windows Forms. Los cinco SQL y el código de ambas aplicaciones proceden de la nueva implementación del equipo. Se conservaron las prácticas independientes de las unidades IV y V y el script opcional de datos adicionales.

## Instalar en una base nueva

En Windows, con SQL Server/LocalDB, `sqlcmd` y .NET SDK 10, ejecuta desde esta carpeta:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -f 65001 -i 1_ANDISA_tablas.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -f 65001 -i 2_ANDISA_triggers.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -f 65001 -i 3_ANDISA_vistas_procedimientos.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -f 65001 -i 4_ANDISA_inserts.sql
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -f 65001 -i Unidad_III/5_ANDISA_roles_usuarios.sql
```

El orden importa: el trigger de vehículos crea su estado cuando se insertan los datos. Los scripts 1 y 4 son para una instalación nueva y no deben repetirse sobre tablas pobladas. Las contraseñas de demostración y los permisos de los tres perfiles están en el script 5. Cámbialas si el sistema se usa fuera de la práctica local.

`ANDISA_datos_adicionales.sql` conserva los ejemplos adicionales de la versión anterior y es opcional; ejecútalo después de los cinco scripts si necesitas más registros.

## Aplicaciones de Unidad VI

```powershell
dotnet build Unidad_VI/AndisaForms/AndisaForms.csproj -c Release
dotnet build Unidad_VI/ANDISA_consola/ANDISA.csproj -c Release
dotnet run -c Release --project Unidad_VI/AndisaForms
dotnet run -c Release --project Unidad_VI/ANDISA_consola
```

También puedes abrir `INICIAR-FORMS.cmd` o `INICIAR-CONSOLA.cmd` directamente: cada lanzador compila su aplicación antes de abrirla y muestra el error si falta el SDK de .NET 10. En ambas aplicaciones se puede elegir SqlClient, OLE DB u ODBC. SqlClient sólo requiere el paquete NuGet; los otros medios necesitan su proveedor o controlador de Windows. El servidor inicial es `(localdb)\MSSQLLocalDB`. Consulta [Unidad VI](Unidad_VI/README.md) para la demostración de seguridad, catálogo, operación y listado.

## Presentación

El equipo debe avisar el lugar y la hora de la presentación. En la revisión deben estar presentes todos los integrantes; cada uno debe explicar su participación y poder demostrarla. Estos puntos son de organización del equipo, no funciones del software.
