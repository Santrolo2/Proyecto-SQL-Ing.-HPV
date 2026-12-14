/* =====================================================================
   ANDISA - Renta de vehículos
   SCRIPT 3 DE 5: Vista, función y procedimientos almacenados
   ===================================================================== */
USE ANDISA;
GO

/* ---------------------------------------------------------------------
   VISTA Y FUNCIÓN DEFINIDA POR EL USUARIO
   --------------------------------------------------------------------- */

CREATE OR ALTER VIEW vcontratos AS
SELECT
    cr.numcontrato,
    cr.fechaini,
    cr.fechafin,
    cr.estatus AS estatus_contrato,
    c.clave AS clave_cliente,
    c.nomcompleto AS nomcliente,
    c.telefono AS telcliente,
    e.clave AS clave_empleado,
    e.nomcompleto AS nomempleado,
    s.numsuc,
    s.descrip AS nomsuc,
    v.numeco,
    v.marca,
    v.modelo,
    v.placas,
    cat.nombre_cat,
    cr.tarifa_dia,
    ve.estatus AS estatus_vehiculo,
    ve.saldo_pendiente
FROM contratos_renta cr
JOIN clientes c ON c.clave = cr.cliente
JOIN empleados e ON e.clave = cr.empleado
JOIN sucursales s ON s.numsuc = cr.numsuc
JOIN vehiculos v ON v.numeco = cr.numeco
JOIN categorias_vehiculo cat ON cat.idcat = v.idcat
JOIN vehiculo_estado ve ON ve.numeco = v.numeco;
GO

CREATE OR ALTER FUNCTION REPOMOVCONTRATO (@NUMCONTRATO INT)
RETURNS TABLE
AS
RETURN (
    SELECT
        cr.numcontrato,
        cr.fechaini,
        cr.fechafin,
        c.nomcompleto AS nomcliente,
        s.descrip AS nomsuc,
        v.numeco,
        v.marca + ' ' + v.modelo AS vehiculo,
        m.nummov,
        m.fechamov,
        CASE m.tipomov
            WHEN 'C' THEN 'CARGO RENTA'
            WHEN 'P' THEN 'PAGO'
            WHEN 'M' THEN 'MULTA / CARGO EXTRA'
        END AS tipo_movimiento,
        m.monto,
        ve.saldo_pendiente
    FROM contratos_renta cr
    JOIN clientes c ON c.clave = cr.cliente
    JOIN sucursales s ON s.numsuc = cr.numsuc
    JOIN vehiculos v ON v.numeco = cr.numeco
    JOIN vehiculo_estado ve ON ve.numeco = v.numeco
    JOIN movimientos_renta m ON m.numcontrato = cr.numcontrato
    WHERE cr.numcontrato = @NUMCONTRATO
);
GO

/* ---------------------------------------------------------------------
   PROCEDIMIENTOS ALMACENADOS
   --------------------------------------------------------------------- */

-- 1. Registrar una renta (transacción con aislamiento REPEATABLE READ)
-- Se utiliza REPEATABLE READ para evitar que una lectura de disponibilidad o saldo
-- cambie concurrentemente antes de confirmar el contrato y su cargo inicial.
CREATE OR ALTER PROCEDURE REGISTRAR_RENTA
    @CLIENTE INT,
    @EMPLEADO INT,
    @NUMSUC SMALLINT,
    @NUMECO VARCHAR(12),
    @FECHAINI SMALLDATETIME,
    @FECHAFIN SMALLDATETIME,
    @MONTO_PAGO_INICIAL MONEY = 0
AS
BEGIN
    SET NOCOUNT ON;
    SET TRANSACTION ISOLATION LEVEL REPEATABLE READ;

    BEGIN TRY
        BEGIN TRAN;

        IF NOT EXISTS (SELECT 1 FROM clientes WHERE clave = @CLIENTE)
        BEGIN
            RAISERROR('EL CLIENTE NO EXISTE', 16, 1);
        END

        IF NOT EXISTS (SELECT 1 FROM empleados WHERE clave = @EMPLEADO AND activo = 1)
        BEGIN
            RAISERROR('EL EMPLEADO NO EXISTE O ESTA INACTIVO', 16, 1);
        END

        IF @FECHAFIN < @FECHAINI
        BEGIN
            RAISERROR('LA FECHA FIN NO PUEDE SER ANTERIOR A LA FECHA INICIO', 16, 1);
        END

        DECLARE @TARIFA MONEY;
        DECLARE @DIAS INT;
        DECLARE @TOTAL_RENTA MONEY;
        DECLARE @NUEVO_CONTRATO INT;

        SELECT @TARIFA = cat.tarifa_dia
        FROM vehiculos v
        JOIN categorias_vehiculo cat ON cat.idcat = v.idcat
        WHERE v.numeco = @NUMECO;

        IF @TARIFA IS NULL
        BEGIN
            RAISERROR('EL VEHICULO NO EXISTE', 16, 1);
        END

        SET @DIAS = DATEDIFF(DAY, @FECHAINI, @FECHAFIN);
        IF @DIAS < 1 SET @DIAS = 1;
        SET @TOTAL_RENTA = @TARIFA * @DIAS;

        INSERT INTO contratos_renta (cliente, empleado, numsuc, numeco, fechaini, fechafin, tarifa_dia, estatus)
        VALUES (@CLIENTE, @EMPLEADO, @NUMSUC, @NUMECO, @FECHAINI, @FECHAFIN, @TARIFA, 'A');

        SET @NUEVO_CONTRATO = SCOPE_IDENTITY();

        -- Cargo total estimado del contrato
        INSERT INTO movimientos_renta (numcontrato, tipomov, monto)
        VALUES (@NUEVO_CONTRATO, 'C', @TOTAL_RENTA);

        -- Pago inicial opcional
        IF @MONTO_PAGO_INICIAL > 0
        BEGIN
            INSERT INTO movimientos_renta (numcontrato, tipomov, monto)
            VALUES (@NUEVO_CONTRATO, 'P', @MONTO_PAGO_INICIAL);
        END

        COMMIT TRAN;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0
            ROLLBACK TRAN;
        THROW;
    END CATCH;
END;
GO

-- 2. Devolución de un vehículo (cierra el contrato y libera el vehículo)
CREATE OR ALTER PROCEDURE REGISTRAR_DEVOLUCION
    @NUMCONTRATO    INT,
    @KM_ENTRADA     INT,
    @CONDICION      VARCHAR(30)  = 'BUENA',
    @CARGO_EXTRA    MONEY        = 0,
    @OBSERVACIONES  VARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRAN;

        DECLARE @ECO VARCHAR(12);

        SELECT @ECO = numeco
        FROM contratos_renta WITH (UPDLOCK)
        WHERE numcontrato = @NUMCONTRATO AND estatus = 'A';

        IF @ECO IS NULL
            THROW 50001, 'EL CONTRATO NO EXISTE O YA ESTA CERRADO', 1;

        INSERT INTO devoluciones (numcontrato, km_entrada, condicion, cargo_extra, observaciones)
        VALUES (@NUMCONTRATO, @KM_ENTRADA, ISNULL(@CONDICION, 'BUENA'), @CARGO_EXTRA, @OBSERVACIONES);

        IF @CARGO_EXTRA > 0
            INSERT INTO movimientos_renta (numcontrato, tipomov, monto)
            VALUES (@NUMCONTRATO, 'M', @CARGO_EXTRA);

        UPDATE contratos_renta SET estatus = 'C' WHERE numcontrato = @NUMCONTRATO;
        UPDATE vehiculo_estado SET estatus = 'D' WHERE numeco = @ECO AND estatus = 'R';

        COMMIT TRAN;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRAN;
        THROW;
    END CATCH;
END;
GO

-- 3. Pago o multa sobre un contrato
CREATE OR ALTER PROCEDURE REGISTRAR_MOVIMIENTO
    @NUMCONTRATO INT,
    @TIPOMOV     CHAR(1),   -- P = pago, M = multa/cargo extra
    @MONTO       MONEY
AS
BEGIN
    SET NOCOUNT ON;

    IF @TIPOMOV NOT IN ('P', 'M')
        THROW 50002, 'EL TIPO DE MOVIMIENTO DEBE SER P (PAGO) O M (MULTA)', 1;

    IF @MONTO IS NULL OR @MONTO <= 0
        THROW 50003, 'EL MONTO DEBE SER MAYOR QUE CERO', 1;

    IF NOT EXISTS (SELECT 1 FROM contratos_renta WHERE numcontrato = @NUMCONTRATO)
        THROW 50004, 'EL CONTRATO NO EXISTE', 1;

    -- El trigger TR_MOVIMIENTOS_RENTA1 actualiza el saldo y valida que el pago no lo exceda
    INSERT INTO movimientos_renta (numcontrato, tipomov, monto)
    VALUES (@NUMCONTRATO, @TIPOMOV, @MONTO);
END;
GO

-- 4. Enviar un vehículo a mantenimiento
CREATE OR ALTER PROCEDURE REGISTRAR_MANTENIMIENTO
    @NUMECO      VARCHAR(12),
    @DESCRIPCION VARCHAR(80),
    @COSTO       MONEY = 0
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRAN;

        DECLARE @ESTATUS CHAR(1);

        SELECT @ESTATUS = estatus
        FROM vehiculo_estado WITH (UPDLOCK)
        WHERE numeco = @NUMECO;

        IF @ESTATUS IS NULL
            THROW 50005, 'EL VEHICULO NO EXISTE', 1;
        IF @ESTATUS = 'R'
            THROW 50006, 'EL VEHICULO ESTA RENTADO; DEBE DEVOLVERSE ANTES DE ENVIARLO A MANTENIMIENTO', 1;
        IF @ESTATUS = 'M'
            THROW 50007, 'EL VEHICULO YA ESTA EN MANTENIMIENTO', 1;

        INSERT INTO mantenimientos (numeco, descripcion, costo)
        VALUES (@NUMECO, @DESCRIPCION, ISNULL(@COSTO, 0));

        DECLARE @IDMANTO INT = CAST(SCOPE_IDENTITY() AS INT);

        UPDATE vehiculo_estado SET estatus = 'M' WHERE numeco = @NUMECO;

        COMMIT TRAN;

        SELECT @IDMANTO AS idmanto;   -- devuelve el id generado
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRAN;
        THROW;
    END CATCH;
END;
GO

-- 5. Cerrar un mantenimiento (el vehículo vuelve a disponible)
CREATE OR ALTER PROCEDURE CERRAR_MANTENIMIENTO
    @IDMANTO  INT,
    @COSTO    MONEY,
    @FECHAFIN SMALLDATETIME = NULL
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    BEGIN TRY
        BEGIN TRAN;

        DECLARE @ECO VARCHAR(12), @FECHAINI SMALLDATETIME;

        SELECT @ECO = numeco, @FECHAINI = fechaini
        FROM mantenimientos WITH (UPDLOCK)
        WHERE idmanto = @IDMANTO AND fechafin IS NULL;

        IF @ECO IS NULL
            THROW 50008, 'EL MANTENIMIENTO NO EXISTE O YA ESTA CERRADO', 1;

        IF @FECHAFIN IS NULL SET @FECHAFIN = GETDATE();

        IF @FECHAFIN < @FECHAINI
            THROW 50009, 'LA FECHA FIN NO PUEDE SER ANTERIOR A LA FECHA INICIO', 1;

        UPDATE mantenimientos SET fechafin = @FECHAFIN, costo = @COSTO WHERE idmanto = @IDMANTO;
        UPDATE vehiculo_estado SET estatus = 'D' WHERE numeco = @ECO AND estatus = 'M';

        COMMIT TRAN;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRAN;
        THROW;
    END CATCH;
END;
GO
