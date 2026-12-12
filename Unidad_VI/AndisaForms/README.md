# Sistema ANDISA · Windows Forms

Desde la raíz del repositorio, con Windows, SDK .NET 10 o posterior, .NET Desktop Runtime 10 y WebView2 Runtime, ejecutar

```powershell
dotnet run --project Unidad_VI/AndisaForms
```

El programa carga los archivos de web en WebView2. Abrir index.html por separado no establece la conexión con C#. El servidor predeterminado es `(localdb)\MSSQLLocalDB`. La base se llama ANDISA. Para otro servidor se necesita un certificado de SQL Server de confianza.

En una instancia nueva, ejecutar ANDISA_tablas.sql y luego, con ANDISA seleccionada, ANDISA_triggers.sql, ANDISA_inserts.sql, ANDISA_vistas.sql y ANDISA_procedural.sql, en ese orden. Para instalar los roles en una LocalDB nueva se usa `pwsh -File Unidad_III/Instalar-Accesos.ps1`. Omitir la instalación si ya existe la base configurada. La consola de la Unidad VI sigue disponible por separado.

## Página 5 · Documento para impresión

Abrir Manual-ANDISA.html en Edge y usar Ctrl+P con papel A4, escala al 100 %, gráficos de fondo activados y encabezados del navegador desactivados. También se incluye la versión PDF.

| Apartado | Ubicación |
|---|---|
| Portada con escudos, lema, institución, carrera, materia, docente, título, lugar y fecha | 1 |
| Índice | 2 |
| Introducción, entorno, motor y lenguaje con versiones | 3 |
| Hardware, software e instalación | 4 |
| Diccionario de las 11 tablas, campos, contenido y tipos | 5 a 8 |
| Diagrama de relaciones | 9 |
| Reglas de negocio y pruebas | 10 |
| Usuarios, permisos y catálogo | 11 |
| Vista, procedimiento, función y cinco disparadores | 12 |
| Operación y listado | 13 |

Quedan fuera de esta versión, por indicación del equipo, los nombres y números de control de la portada y las conclusiones personales sobre el curso. Para la entrega definitiva se deben incorporar y actualizar el índice.

## Página 6 · Guion de revisión

1. Abrir en SSMS el Explorador de objetos, equivalente actual del administrador indicado en la guía. Expandir ANDISA y enseñar tablas, vistas, programación, seguridad y disparadores bajo las tablas. Deben aparecer 11 tablas, una vista, un procedimiento, una función y cinco disparadores.
2. En una base de demostración con datos iniciales, seleccionar la base y abrir Revision.sql en una ventana nueva del editor de consultas. Ejecutar como propietario. Mostrar los rechazos por minoría de edad y doble renta, el cargo generado y el regreso de la unidad a disponible. La prueba se revierte y puede consumir folios.
3. Usar la autenticación de Windows de una cuenta con permisos completos para mostrar el catálogo. Agregar un cliente adulto con licencia única, seleccionar la fila, modificarla y eliminar el registro de prueba antes de asociarlo a un contrato.
4. Cerrar sesión. Con las credenciales SQL de andisa_mostrador, comprobar que solo se ven identificador y nombre en el catálogo. Elegir Operación y seleccionar un empleado activo y una unidad disponible. La renta confirmada se guarda de forma permanente. Usar una base de demostración o datos autorizados. El programa no realiza devoluciones.
5. Con andisa_auditoria, generar el reporte, filtrar por PAGO y exportar el resultado en CSV. Si no hay movimientos, registrar primero una renta con anticipo. Con andisa_flota, mostrar el registro de mantenimiento. La identidad de Windows con permisos de propietario permite recorrer todos los módulos.
6. El equipo debe avisar lugar y hora de presentación, asistir completo y preparar una explicación individual de su participación. Estas acciones se verifican presencialmente.

## Comprobaciones realizadas

En una copia temporal de las tablas y rutinas se probaron el acceso de Windows, alta, edición y baja de un cliente, mantenimiento, dos rentas y consulta de movimientos desde WebView2. Los cargos de 550 y 750 MXN menos dos pagos de 40 MXN dieron 1,220 MXN. El filtro de pagos devolvió dos filas. Revision.sql rechazó al menor y la segunda renta de una unidad ocupada. En ANDISA se consultaron los permisos de los roles con EXECUTE AS USER. Esa comprobación no prueba las contraseñas de las cuentas SQL.

Los importes del reporte representan el neto del conjunto filtrado. El saldo que guarda la base corresponde al vehículo. El procedimiento usa REPEATABLE READ. El evento de movimientos del repositorio está diseñado para las inserciones individuales que realiza ese procedimiento. Evitar cargas de varios movimientos de una misma unidad en una sola sentencia.
