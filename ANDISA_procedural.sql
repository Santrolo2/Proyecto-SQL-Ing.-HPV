
-- =============================================
-- 4. PROCEDIMIENTO ALMACENADO CON TRANSACCIÓN Y AISLAMIENTO
-- =============================================

-- Ejecutar en ANDISA. REPEATABLE READ conserva las lecturas de la tarifa y el
-- empleado. UPDLOCK ordena las solicitudes que van a cambiar el mismo vehiculo.
CREATE OR ALTER PROCEDURE dbo.REGISTRAR_RENTA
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
    DECLARE @TRAN_EXTERNA INT = @@TRANCOUNT;
    DECLARE @PUNTO_CREADO BIT = 0;

    BEGIN TRY
        IF @TRAN_EXTERNA = 0
            BEGIN TRAN;
        ELSE
        BEGIN
            SAVE TRANSACTION InicioRenta;
            SET @PUNTO_CREADO = 1;
        END;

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
        FROM dbo.vehiculos v
        JOIN dbo.categorias_vehiculo cat ON cat.idcat = v.idcat
        WHERE v.numeco = @NUMECO;

        IF @TARIFA IS NULL
        BEGIN
            RAISERROR('EL VEHICULO NO EXISTE', 16, 1);
        END

        -- La segunda solicitud espera aqui y vuelve a comprobar el estado
        -- tras el COMMIT o ROLLBACK de la primera, antes de crear un contrato.
        DECLARE @ESTATUS CHAR(1);
        SELECT @ESTATUS = estatus
        FROM dbo.vehiculo_estado WITH (UPDLOCK)
        WHERE numeco = @NUMECO;

        IF @ESTATUS IS NULL OR @ESTATUS <> 'D'
            RAISERROR('EL VEHICULO NO ESTA DISPONIBLE PARA RENTA', 16, 1);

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

        IF @TRAN_EXTERNA = 0
            COMMIT TRAN;
    END TRY
    BEGIN CATCH
        IF @TRAN_EXTERNA = 0 AND XACT_STATE() <> 0
            ROLLBACK TRAN;
        ELSE IF @PUNTO_CREADO = 1 AND XACT_STATE() = 1
            ROLLBACK TRANSACTION InicioRenta;
        -- Si la transaccion externa queda invalidada, su propietario la revierte.
        THROW;
    END CATCH;
END;
GO
