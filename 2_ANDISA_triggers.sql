/* =====================================================================
   ANDISA - Renta de vehículos
   SCRIPT 2 DE 5: Triggers
   (ejecutar ANTES de los inserts: TR_VEHICULOS1 crea el estado de cada
    vehículo al insertarlo)
   ===================================================================== */
USE ANDISA;
GO

/* ---------------------------------------------------------------------
   TRIGGERS DE VALIDACIÓN Y CONTROL
   --------------------------------------------------------------------- */

CREATE OR ALTER TRIGGER TR_CLIENTES1 ON clientes
FOR INSERT, UPDATE
AS
BEGIN
    IF EXISTS (SELECT * FROM inserted WHERE edad < 18)
    BEGIN
        ROLLBACK TRAN;
        RAISERROR('EL CLIENTE DEBE SER MAYOR DE EDAD', 16, 1);
        RETURN;
    END

    IF EXISTS (SELECT * FROM inserted WHERE genero NOT IN ('F', 'M'))
    BEGIN
        ROLLBACK TRAN;
        RAISERROR('EL GENERO DEBE SER F o M', 16, 1);
        RETURN;
    END
END;
GO

CREATE OR ALTER TRIGGER TR_VEHICULOS1 ON vehiculos
FOR INSERT
AS
BEGIN
    INSERT INTO vehiculo_estado (numeco, estatus, saldo_pendiente)
    SELECT numeco, 'D', 0
    FROM inserted;
END;
GO

CREATE OR ALTER TRIGGER TR_CONTRATOS1 ON contratos_renta
FOR INSERT
AS
BEGIN
    -- Verifica que el vehículo esté disponible ('D')
    IF EXISTS (
        SELECT 1
        FROM inserted i
        JOIN vehiculo_estado ve ON ve.numeco = i.numeco
        WHERE ve.estatus <> 'D'
    )
    BEGIN
        ROLLBACK TRAN;
        RAISERROR('EL VEHICULO NO ESTA DISPONIBLE PARA RENTA', 16, 1);
        RETURN;
    END

    -- Marca el vehículo como rentado ('R')
    UPDATE ve
    SET estatus = 'R'
    FROM vehiculo_estado ve
    JOIN inserted i ON i.numeco = ve.numeco;

    INSERT INTO auditoria_cambios (tabla_afectada, accion, referencia)
    SELECT 'contratos_renta', 'INSERT', 'Contrato #' + CAST(numcontrato AS VARCHAR(15)) + ' - Eco ' + numeco
    FROM inserted;
END;
GO

CREATE OR ALTER TRIGGER TR_MOVIMIENTOS_RENTA1 ON movimientos_renta
FOR INSERT
AS
BEGIN
    -- Actualiza saldo_pendiente del vehículo asociado al contrato:
    -- 'C' (cargo) y 'M' (multa) aumentan saldo_pendiente; 'P' (pago) lo disminuye
    UPDATE ve
    SET saldo_pendiente = ve.saldo_pendiente +
        CASE i.tipomov
            WHEN 'C' THEN i.monto
            WHEN 'M' THEN i.monto
            WHEN 'P' THEN -i.monto
            ELSE 0
        END
    FROM vehiculo_estado ve
    JOIN contratos_renta cr ON cr.numeco = ve.numeco
    JOIN inserted i ON i.numcontrato = cr.numcontrato;

    IF EXISTS (
        SELECT 1
        FROM vehiculo_estado ve
        JOIN contratos_renta cr ON cr.numeco = ve.numeco
        JOIN inserted i ON i.numcontrato = cr.numcontrato
        WHERE ve.saldo_pendiente < 0
    )
    BEGIN
        ROLLBACK TRAN;
        RAISERROR('EL PAGO EXCEDE EL SALDO PENDIENTE DEL VEHICULO', 16, 1);
        RETURN;
    END
END;
GO

CREATE OR ALTER TRIGGER TR_MOVIMIENTOS_RENTA2 ON movimientos_renta
FOR UPDATE, DELETE
AS
BEGIN
    ROLLBACK TRAN;
    RAISERROR('NO SE PERMITE MODIFICAR NI ELIMINAR MOVIMIENTOS DE RENTA', 16, 1);
END;
GO

/* ---------------------------------------------------------------------
   TRIGGERS DE AUDITORÍA (la columna "usuario" se llena sola)
   --------------------------------------------------------------------- */

CREATE OR ALTER TRIGGER TR_CLIENTES2 ON clientes
FOR DELETE
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO auditoria_cambios (tabla_afectada, accion, referencia)
    SELECT 'clientes', 'DELETE',
           LEFT('Cliente #' + CAST(clave AS VARCHAR(11)) + ' - ' + nomcompleto, 40)
    FROM deleted;
END;
GO

CREATE OR ALTER TRIGGER TR_VEHICULOS2 ON vehiculos
FOR DELETE
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO auditoria_cambios (tabla_afectada, accion, referencia)
    SELECT 'vehiculos', 'DELETE', LEFT('Eco ' + numeco + ' - ' + marca + ' ' + modelo, 40)
    FROM deleted;
END;
GO

CREATE OR ALTER TRIGGER TR_MANTENIMIENTOS1 ON mantenimientos
FOR INSERT, DELETE
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO auditoria_cambios (tabla_afectada, accion, referencia)
    SELECT 'mantenimientos', 'INSERT', LEFT('Mant #' + CAST(idmanto AS VARCHAR(11)) + ' - Eco ' + numeco, 40)
    FROM inserted
    UNION ALL
    SELECT 'mantenimientos', 'DELETE', LEFT('Mant #' + CAST(idmanto AS VARCHAR(11)) + ' - Eco ' + numeco, 40)
    FROM deleted;
END;
GO
