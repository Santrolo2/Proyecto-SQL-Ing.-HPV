-- Unidad III | Ejecutar todo en SSMS como administrador, con ANDISA ya instalada.
-- Guardar las claves nuevas en un gestor de contrasenas al terminar.
-- Solo aparecen una vez en Resultados. No compartir ni subir ese resultado.
-- Al repetir el script se conservan los logins y sus claves.
USE ANDISA;
SET NOCOUNT ON;
SET XACT_ABORT ON;
IF @@TRANCOUNT <> 0 THROW 51000, 'Ejecute el script sin una transaccion abierta.', 1;

BEGIN TRY
BEGIN TRANSACTION;

-- 1. Credenciales y logins de servidor.
DECLARE @cuentas TABLE (
    id int IDENTITY PRIMARY KEY,
    nombre sysname UNIQUE,
    clave_nueva varchar(64) NULL
);
INSERT INTO @cuentas (nombre)
VALUES ('andisa_mostrador'), ('andisa_flota'), ('andisa_auditoria');

DECLARE @id int = 1, @nombre sysname, @clave varchar(64), @sql nvarchar(max);
WHILE @id <= (SELECT COUNT(*) FROM @cuentas)
BEGIN
    SELECT @nombre = nombre FROM @cuentas WHERE id = @id;
    IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = @nombre)
    BEGIN
        -- 24 bytes aleatorios por cuenta y un prefijo para la complejidad.
        SET @clave = 'Az7!' + CONVERT(varchar(48), CRYPT_GEN_RANDOM(24), 2);
        SET @sql = N'CREATE LOGIN ' + QUOTENAME(@nombre)
            + N' WITH PASSWORD = ' + QUOTENAME(@clave, '''')
            + N', DEFAULT_DATABASE = [ANDISA], CHECK_POLICY = ON;';
        EXEC (@sql);
        UPDATE @cuentas SET clave_nueva = @clave WHERE id = @id;
    END
    ELSE IF NOT EXISTS (SELECT 1 FROM sys.sql_logins WHERE name = @nombre AND is_disabled = 0)
        THROW 51002, 'Ya existe una cuenta incompatible o deshabilitada. Revise los logins de ANDISA.', 1;
    SET @id += 1;
END;

-- 2. Roles y usuarios de la base ANDISA.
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
    WHERE u.name IN (SELECT nombre FROM @cuentas)
      AND (u.type <> 'S' OR l.sid IS NULL)
)
    THROW 51001, 'Un usuario existente no corresponde a su login de SQL Server.', 1;

-- 3. Membresias y permisos.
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
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;

-- 4. Mostrar las claves solo despues de confirmar todos los cambios.
SELECT nombre AS [Login], clave_nueva AS [Clave nueva],
       CASE WHEN clave_nueva IS NULL THEN 'Existente' ELSE 'Creado' END AS Estado
FROM @cuentas ORDER BY id;
