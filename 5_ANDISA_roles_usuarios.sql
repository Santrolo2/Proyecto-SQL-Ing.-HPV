/* =====================================================================
   ANDISA - Renta de vehículos
   SCRIPT 5 DE 5: Roles, usuarios y permisos
   3 roles: administrador, mostrador, supervisor
   3 usuarios: uno por rol
   (requiere los scripts 1, 2 y 3; CAMBIA las contraseñas antes de ejecutar)
   ===================================================================== */

-- 1. INICIOS DE SESIÓN (a nivel servidor) -----------------------------
USE master;
GO

IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = 'usr_admin')
    CREATE LOGIN usr_admin      WITH PASSWORD = 'admin1',      CHECK_POLICY = OFF;
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = 'usr_mostrador')
    CREATE LOGIN usr_mostrador  WITH PASSWORD = 'mostrador1',  CHECK_POLICY = OFF;
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = 'usr_supervisor')
    CREATE LOGIN usr_supervisor WITH PASSWORD = 'supervisor1', CHECK_POLICY = OFF;
GO

-- 2. USUARIOS EN LA BASE DE DATOS -------------------------------------
USE ANDISA;
GO

IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'usr_admin')
    CREATE USER usr_admin      FOR LOGIN usr_admin;
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'usr_mostrador')
    CREATE USER usr_mostrador  FOR LOGIN usr_mostrador;
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'usr_supervisor')
    CREATE USER usr_supervisor FOR LOGIN usr_supervisor;
GO

-- 3. ROLES -------------------------------------------------------------
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'rol_administrador')
    CREATE ROLE rol_administrador;
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'rol_mostrador')
    CREATE ROLE rol_mostrador;
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'rol_supervisor')
    CREATE ROLE rol_supervisor;
GO

-- 4. PERMISOS ----------------------------------------------------------
-- Administrador: control total de la base
GRANT CONTROL ON DATABASE::ANDISA TO rol_administrador;

-- Mostrador: consulta, alta de clientes y operaciones por procedimiento (sin borrar)
GRANT SELECT  ON dbo.clientes            TO rol_mostrador;
GRANT SELECT  ON dbo.vehiculos           TO rol_mostrador;
GRANT SELECT  ON dbo.vehiculo_estado     TO rol_mostrador;
GRANT SELECT  ON dbo.categorias_vehiculo TO rol_mostrador;
GRANT SELECT  ON dbo.sucursales          TO rol_mostrador;
GRANT SELECT  ON dbo.empleados           TO rol_mostrador;
GRANT SELECT  ON dbo.vcontratos          TO rol_mostrador;
GRANT SELECT  ON dbo.REPOMOVCONTRATO     TO rol_mostrador;
GRANT INSERT  ON dbo.clientes            TO rol_mostrador;
GRANT EXECUTE ON dbo.REGISTRAR_RENTA      TO rol_mostrador;
GRANT EXECUTE ON dbo.REGISTRAR_DEVOLUCION TO rol_mostrador;
GRANT EXECUTE ON dbo.REGISTRAR_MOVIMIENTO TO rol_mostrador;

-- Supervisor: consulta todo y gestiona mantenimientos por procedimiento (sin borrar)
GRANT SELECT  ON SCHEMA::dbo TO rol_supervisor;
GRANT EXECUTE ON dbo.REGISTRAR_MANTENIMIENTO TO rol_supervisor;
GRANT EXECUTE ON dbo.CERRAR_MANTENIMIENTO    TO rol_supervisor;
DENY  DELETE  ON SCHEMA::dbo TO rol_supervisor;
GO

-- 5. ASIGNAR CADA USUARIO A SU ROL -------------------------------------
IF IS_ROLEMEMBER('rol_administrador', 'usr_admin') = 0
    ALTER ROLE rol_administrador ADD MEMBER usr_admin;
IF IS_ROLEMEMBER('rol_mostrador', 'usr_mostrador') = 0
    ALTER ROLE rol_mostrador ADD MEMBER usr_mostrador;
IF IS_ROLEMEMBER('rol_supervisor', 'usr_supervisor') = 0
    ALTER ROLE rol_supervisor ADD MEMBER usr_supervisor;
GO
