# Unidad VI: consola y Forms

La implementación nueva está en [AndisaForms](AndisaForms/) y [ANDISA_consola](ANDISA_consola/). Ambos proyectos usan .NET 10 y se conectan a la base `ANDISA` mediante SqlClient, OLE DB u ODBC. Al iniciar sesión se puede elegir autenticación de Windows o un usuario SQL definido en [5_ANDISA_roles_usuarios.sql](../5_ANDISA_roles_usuarios.sql).

Para entrar con un perfil de la práctica, deja el servidor `(localdb)\MSSQLLocalDB`, elige **SqlClient** y escribe el usuario y la contraseña del script 5. En Forms, la casilla «Autenticación de Windows» debe quedar desmarcada. En consola, al elegir SqlClient se solicita el usuario SQL si aún no está configurado. Si quieres entrar con tu cuenta de Windows, marca esa casilla en Forms o elige `S` al configurar la consola.

Para la demostración solicitada:

1. **Seguridad:** inicia sesión con perfiles distintos y observa qué operaciones permite o rechaza SQL Server.
2. **Catálogo:** abre la sección de clientes o vehículos; también permite registrar clientes según el rol.
3. **Operación:** registra un mantenimiento. Ambas aplicaciones llaman a `REGISTRAR_MANTENIMIENTO`, que cambia el estado del vehículo en una transacción; el perfil supervisor tiene permiso para ejecutarlo.
4. **Consulta en listado:** la consola imprime resultados de `SELECT` en tablas; Forms los presenta en `DataGridView`. Se incluyen clientes, vehículos, mantenimientos y contratos de la vista `vcontratos`.

En una copia nueva, compila los proyectos antes de usar los lanzadores de la raíz. El servidor inicial es `(localdb)\MSSQLLocalDB`; se puede cambiar en el login de Forms o en la opción 4 de la consola. La interfaz muestra opciones adicionales de alta/baja, pero SQL Server deniega las que el usuario no tiene autorizadas.
