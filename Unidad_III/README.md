# Unidad III: seguridad

El archivo [5_ANDISA_roles_usuarios.sql](../5_ANDISA_roles_usuarios.sql) de la nueva implementación define los logins `usr_admin`, `usr_mostrador` y `usr_supervisor`, sus usuarios, roles y permisos. Se ejecuta después de los scripts 1 a 3 del [README principal](../README.md). Las claves son de demostración y están escritas en ese SQL.

- Administrador: control de la base.
- Mostrador: consulta, alta de clientes y operaciones de renta por procedimiento.
- Supervisor: consulta y operaciones de mantenimiento por procedimiento.

El inicio de sesión de las aplicaciones permite comprobar los accesos con cada perfil. SQL Server aplica los permisos incluso si se intenta una opción no autorizada.
