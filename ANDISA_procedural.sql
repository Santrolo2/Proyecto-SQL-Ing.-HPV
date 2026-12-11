
-- =============================================
-- 4. PROCEDIMIENTO ALMACENADO CON TRANSACCIÓN Y AISLAMIENTO
-- =============================================

-- Se utiliza REPEATABLE READ para evitar que una lectura de disponibilidad o saldo
-- cambie concurrentemente antes de confirmar el contrato y su cargo inicial.
CREATE PROCEDURE REGISTRAR_RENTA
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