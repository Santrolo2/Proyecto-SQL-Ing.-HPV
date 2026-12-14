-- Unidad III | ANDISA. Ejecutar con una cuenta propietaria:
-- sqlcmd -S "(localdb)\MSSQLLocalDB" -E -b -i Unidad_III\ANDISA_accesos.sql
-- Credenciales de demostracion. No utilizar estas claves en produccion.
USE master;
SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF SUSER_ID(N'andisa_mostrador') IS NULL
    CREATE LOGIN andisa_mostrador WITH PASSWORD = 'Demo#2026_1', DEFAULT_DATABASE = ANDISA, CHECK_POLICY = ON;
ELSE
    ALTER LOGIN andisa_mostrador WITH PASSWORD = 'Demo#2026_1', DEFAULT_DATABASE = ANDISA;

IF SUSER_ID(N'andisa_flota') IS NULL
    CREATE LOGIN andisa_flota WITH PASSWORD = 'Demo#2026_2', DEFAULT_DATABASE = ANDISA, CHECK_POLICY = ON;
ELSE
    ALTER LOGIN andisa_flota WITH PASSWORD = 'Demo#2026_2', DEFAULT_DATABASE = ANDISA;

IF SUSER_ID(N'andisa_auditoria') IS NULL
    CREATE LOGIN andisa_auditoria WITH PASSWORD = 'Demo#2026_3', DEFAULT_DATABASE = ANDISA, CHECK_POLICY = ON;
ELSE
    ALTER LOGIN andisa_auditoria WITH PASSWORD = 'Demo#2026_3', DEFAULT_DATABASE = ANDISA;

USE ANDISA;

IF DATABASE_PRINCIPAL_ID(N'rol_mostrador') IS NULL CREATE ROLE rol_mostrador AUTHORIZATION dbo;
IF DATABASE_PRINCIPAL_ID(N'rol_flota') IS NULL CREATE ROLE rol_flota AUTHORIZATION dbo;
IF DATABASE_PRINCIPAL_ID(N'rol_auditoria') IS NULL CREATE ROLE rol_auditoria AUTHORIZATION dbo;

IF DATABASE_PRINCIPAL_ID(N'andisa_mostrador') IS NULL
    CREATE USER andisa_mostrador FOR LOGIN andisa_mostrador WITH DEFAULT_SCHEMA = dbo;
IF DATABASE_PRINCIPAL_ID(N'andisa_flota') IS NULL
    CREATE USER andisa_flota FOR LOGIN andisa_flota WITH DEFAULT_SCHEMA = dbo;
IF DATABASE_PRINCIPAL_ID(N'andisa_auditoria') IS NULL
    CREATE USER andisa_auditoria FOR LOGIN andisa_auditoria WITH DEFAULT_SCHEMA = dbo;

IF EXISTS (
    SELECT 1 FROM sys.database_principals AS u
    LEFT JOIN sys.sql_logins AS l ON l.name = u.name AND l.sid = u.sid
    WHERE u.name IN (N'andisa_mostrador', N'andisa_flota', N'andisa_auditoria')
      AND (u.type <> 'S' OR l.sid IS NULL)
)
    THROW 51001, 'Un usuario existente no corresponde a su login de SQL Server.', 1;

IF IS_ROLEMEMBER('rol_mostrador', 'andisa_mostrador') = 0
    ALTER ROLE rol_mostrador ADD MEMBER andisa_mostrador;
IF IS_ROLEMEMBER('rol_flota', 'andisa_flota') = 0
    ALTER ROLE rol_flota ADD MEMBER andisa_flota;
IF IS_ROLEMEMBER('rol_auditoria', 'andisa_auditoria') = 0
    ALTER ROLE rol_auditoria ADD MEMBER andisa_auditoria;

-- Mostrador identifica a las partes y el vehiculo, y registra la renta por el procedimiento.
GRANT SELECT ON OBJECT::dbo.clientes (clave, nomcompleto) TO rol_mostrador;
GRANT SELECT ON OBJECT::dbo.empleados (clave, nomcompleto, activo) TO rol_mostrador;
GRANT SELECT ON OBJECT::dbo.vehiculos TO rol_mostrador;
GRANT SELECT ON OBJECT::dbo.vehiculo_estado TO rol_mostrador;
GRANT SELECT ON OBJECT::dbo.categorias_vehiculo TO rol_mostrador;
GRANT SELECT ON OBJECT::dbo.sucursales TO rol_mostrador;
GRANT EXECUTE ON OBJECT::dbo.REGISTRAR_RENTA TO rol_mostrador;
DENY INSERT, UPDATE, DELETE ON OBJECT::dbo.contratos_renta TO rol_mostrador;
DENY INSERT, UPDATE, DELETE ON OBJECT::dbo.movimientos_renta TO rol_mostrador;
DENY SELECT ON OBJECT::dbo.auditoria_cambios TO rol_mostrador;

-- Flota consulta las unidades y documenta el trabajo de mantenimiento.
GRANT SELECT ON OBJECT::dbo.vehiculos TO rol_flota;
GRANT SELECT ON OBJECT::dbo.sucursales TO rol_flota;
GRANT SELECT, INSERT ON OBJECT::dbo.mantenimientos TO rol_flota;
GRANT UPDATE ON OBJECT::dbo.mantenimientos (fechafin, descripcion, costo) TO rol_flota;
DENY DELETE ON OBJECT::dbo.mantenimientos TO rol_flota;
DENY SELECT ON OBJECT::dbo.clientes TO rol_flota;
DENY EXECUTE ON OBJECT::dbo.REGISTRAR_RENTA TO rol_flota;

-- Auditoria consulta los reportes y la bitacora que alimentan los triggers.
GRANT SELECT ON OBJECT::dbo.vcontratos TO rol_auditoria;
GRANT SELECT ON OBJECT::dbo.REPOMOVCONTRATO TO rol_auditoria;
GRANT SELECT ON OBJECT::dbo.auditoria_cambios TO rol_auditoria;
DENY INSERT, UPDATE, DELETE ON OBJECT::dbo.auditoria_cambios TO rol_auditoria;
DENY EXECUTE ON OBJECT::dbo.REGISTRAR_RENTA TO rol_auditoria;

COMMIT TRANSACTION;
