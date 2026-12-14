# Unidad III: accesos de ANDISA

[`ANDISA_accesos.sql`](ANDISA_accesos.sql) es el único archivo que define los tres logins, sus contraseñas de demostración, los usuarios de la base, los roles y sus permisos. Requiere que ANDISA ya tenga sus tablas, vistas, función y procedimiento de renta.

Desde la raíz del repositorio, con una cuenta administradora de la instancia:

```powershell
sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -f 65001 -i Unidad_III\ANDISA_accesos.sql
```

El script crea los logins que faltan, restablece las claves de los existentes, crea usuarios y roles de ANDISA si faltan, asigna membresías y aplica `GRANT`/`DENY`. Se puede volver a ejecutar. Las contraseñas están en texto claro en ese archivo; son únicamente para demostración.

| Perfil SQL | Uso principal |
|---|---|
| `andisa_mostrador` / `rol_mostrador` | Consultar datos necesarios y ejecutar `REGISTRAR_RENTA`; no insertar contratos directamente. |
| `andisa_flota` / `rol_flota` | Consultar vehículos y registrar o cerrar mantenimientos. |
| `andisa_auditoria` / `rol_auditoria` | Consultar vista de contratos, movimientos y bitácora; no modificarla. |

Los permisos efectivos los decide SQL Server. Consola y Forms consultan esos permisos al iniciar sesión y presentan las opciones correspondientes. Una sesión con la cuenta propietaria de Windows puede tener más permisos que estos perfiles.
