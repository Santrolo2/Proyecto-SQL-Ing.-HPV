-- Abrir una ventana nueva de SSMS en ANDISA con permisos de propietario.
-- No ejecutar dentro de una transacción previa.
SET NOCOUNT ON;
IF @@TRANCOUNT <> 0 THROW 51000, 'Use una conexión sin transacciones abiertas.', 1;
IF OBJECT_ID('dbo.REGISTRAR_RENTA') IS NULL THROW 51001, 'Seleccione la base ANDISA.', 1;

SELECT DB_NAME() AS base_actual, type_desc, name
FROM sys.objects WHERE is_ms_shipped=0 AND type IN ('U','V','P','IF','TR')
ORDER BY type_desc, name;
SELECT ORIGINAL_LOGIN() AS inicio_sesion, USER_NAME() AS usuario_actual;
SELECT u.name AS usuario, r.name AS rol, p.state_desc AS acceso,
       p.permission_name AS permiso, OBJECT_NAME(p.major_id) AS objeto,
       COL_NAME(p.major_id, p.minor_id) AS columna
FROM sys.database_role_members m
JOIN sys.database_principals u ON u.principal_id=m.member_principal_id
JOIN sys.database_principals r ON r.principal_id=m.role_principal_id
JOIN sys.database_permissions p ON p.grantee_principal_id=r.principal_id
WHERE p.class=1 AND r.name IN ('rol_mostrador','rol_flota','rol_auditoria')
ORDER BY usuario, objeto, columna, permiso;

-- Un dato de nacimiento que representa a un menor debe activar TR_CLIENTES1.
BEGIN TRY
    BEGIN TRANSACTION;
    UPDATE dbo.clientes SET fechanac=GETDATE() WHERE clave=(SELECT MIN(clave) FROM dbo.clientes);
    ROLLBACK;
    THROW 51002, 'No se rechazó al menor o faltan clientes.', 1;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT>0 ROLLBACK;
    IF ERROR_MESSAGE() NOT LIKE '%MAYOR DE EDAD%' THROW;
    SELECT ERROR_MESSAGE() AS rechazo_esperado;
END CATCH;

DECLARE @cliente int=(SELECT MIN(clave) FROM dbo.clientes),
        @empleado int=(SELECT MIN(clave) FROM dbo.empleados WHERE activo=1),
        @eco varchar(12), @s smallint, @inicio smalldatetime=GETDATE(),
        @fin smalldatetime=DATEADD(day,1,GETDATE()), @contrato int;
SELECT TOP (1) @eco=v.numeco,@s=v.numsuc FROM dbo.vehiculos v
JOIN dbo.vehiculo_estado e ON v.numeco=e.numeco WHERE e.estatus='D' ORDER BY v.numeco;
IF @eco IS NULL OR @cliente IS NULL OR @empleado IS NULL
    THROW 51003, 'Se requiere una unidad disponible, un cliente y un empleado activo.', 1;

-- La prueba consume folios IDENTITY aun al revertir las filas.
BEGIN TRY
    BEGIN TRANSACTION;
    EXEC dbo.REGISTRAR_RENTA @cliente,@empleado,@s,@eco,@inicio,@fin;
    SELECT @contrato=MAX(numcontrato) FROM dbo.vcontratos WHERE numeco=@eco;
    SELECT * FROM dbo.vcontratos WHERE numcontrato=@contrato;
    SELECT * FROM dbo.REPOMOVCONTRATO(@contrato);
    IF NOT EXISTS(SELECT 1 FROM dbo.REPOMOVCONTRATO(@contrato) WHERE monto>0)
        THROW 51004, 'Falta el cargo de renta.', 1;
    BEGIN TRY
        EXEC dbo.REGISTRAR_RENTA @cliente,@empleado,@s,@eco,@inicio,@fin;
        THROW 51005, 'Se permitió la doble renta.', 1;
    END TRY
    BEGIN CATCH
        IF ERROR_MESSAGE() NOT LIKE '%NO ESTA DISPONIBLE%' THROW;
        SELECT ERROR_MESSAGE() AS rechazo_esperado;
    END CATCH;
    ROLLBACK;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT>0 ROLLBACK;
    THROW;
END CATCH;
SELECT numeco,estatus,saldo_pendiente FROM dbo.vehiculo_estado WHERE numeco=@eco;

-- El alta y el cierre del mismo servicio deben generar dos eventos distintos.
BEGIN TRY
    BEGIN TRANSACTION;
    INSERT dbo.mantenimientos(numeco,descripcion) VALUES (@eco,'Prueba de bitácora');
    DECLARE @folio int=SCOPE_IDENTITY();
    UPDATE dbo.mantenimientos SET fechafin=GETDATE(),costo=125
      WHERE idmanto=@folio AND fechafin IS NULL;
    DECLARE @ref varchar(40)=CONCAT('Mtto #',@folio,' - ',@eco);
    SELECT fecha_reg, tabla_afectada, accion, referencia FROM dbo.auditoria_cambios
      WHERE tabla_afectada='mantenimientos' AND referencia=@ref ORDER BY idaudit;
    IF (SELECT COUNT(DISTINCT accion) FROM dbo.auditoria_cambios
        WHERE tabla_afectada='mantenimientos' AND referencia=@ref AND accion IN ('INSERT','UPDATE'))<>2
        THROW 51006, 'La bitácora no registró el alta y el cierre.', 1;
    ROLLBACK;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT>0 ROLLBACK;
    THROW;
END CATCH;
