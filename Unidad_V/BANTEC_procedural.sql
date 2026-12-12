USE BANTEC;
GO
-- Unidad V. Ejecutar sobre BANTEC después de cargar los metadatos y datos de clase.
-- La eliminación de cuentas se controla antes de borrar sus filas relacionadas.
DROP TRIGGER IF EXISTS dbo.TR_CLIENTES1;
DROP TRIGGER IF EXISTS dbo.TR_CUENTAS2;
DROP TRIGGER IF EXISTS dbo.TR_CUENTASALDO1;
DROP TRIGGER IF EXISTS dbo.TR_MOVIMIENTOS;
GO
-- Conservar expresamente TR_CUENTAS1 y TR_MOVIMIENTOS2.
IF OBJECT_ID('dbo.TR_CUENTAS1','TR') IS NULL
    THROW 51001, 'Falta TR_CUENTAS1 de los metadatos originales.', 1;
IF OBJECT_ID('dbo.TR_MOVIMIENTOS2','TR') IS NULL
    THROW 51002, 'Falta TR_MOVIMIENTOS2 de los metadatos originales.', 1;
GO
-- Una baja con ON DELETE CASCADE perdería el saldo y los movimientos antes
-- de que un trigger AFTER DELETE pudiera consultarlos.
ALTER TABLE dbo.cuentasaldo DROP CONSTRAINT fk_cuentasaldo_cuentas;
ALTER TABLE dbo.movimientos DROP CONSTRAINT fk_movimientos_cuentas;
ALTER TABLE dbo.cuentas DROP CONSTRAINT fk_cuentas_clientes;
ALTER TABLE dbo.cuentas DROP CONSTRAINT fk_cuentas_sucursales;
GO
ALTER TABLE dbo.cuentas ADD CONSTRAINT fk_cuentas_clientes
    FOREIGN KEY (cliente) REFERENCES dbo.clientes(clave);
ALTER TABLE dbo.cuentas ADD CONSTRAINT fk_cuentas_sucursales
    FOREIGN KEY (numsuc) REFERENCES dbo.sucursales(numsuc);
ALTER TABLE dbo.cuentasaldo ADD CONSTRAINT fk_cuentasaldo_cuentas
    FOREIGN KEY (numcta) REFERENCES dbo.cuentas(numcta);
ALTER TABLE dbo.movimientos ADD CONSTRAINT fk_movimientos_cuentas
    FOREIGN KEY (numcta) REFERENCES dbo.cuentas(numcta);
GO
IF NOT EXISTS(SELECT 1 FROM sys.indexes WHERE object_id=OBJECT_ID('dbo.cuentas') AND name='UX_cuentas_cliente')
    CREATE UNIQUE INDEX UX_cuentas_cliente ON dbo.cuentas(cliente);
IF NOT EXISTS(SELECT 1 FROM sys.check_constraints WHERE parent_object_id=OBJECT_ID('dbo.cuentasaldo') AND name='CK_cuentasaldo_no_negativo')
    ALTER TABLE dbo.cuentasaldo ADD CONSTRAINT CK_cuentasaldo_no_negativo CHECK(saldo >= 0);
GO
IF OBJECT_ID('dbo.cuentas_baja','U') IS NULL
    CREATE TABLE dbo.cuentas_baja
    (
        numcta CHAR(12) NOT NULL,
        cliente INT NOT NULL,
        numsuc SMALLINT NOT NULL,
        fechaap SMALLDATETIME NOT NULL,
        fechabaja DATETIME2(0) NOT NULL
    );
GO
CREATE OR ALTER PROCEDURE dbo.GUARDAR_CLIENTE
    @CLAVE INT OUTPUT,
    @APPATERNO VARCHAR(15), @APMATERNO VARCHAR(15),
    @NOMBRE VARCHAR(20), @FECHANAC SMALLDATETIME,
    @GENERO CHAR(1), @DOMICILIO VARCHAR(50),
    @TELEFONO VARCHAR(15) = '', @EMAIL VARCHAR(30) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    IF @FECHANAC IS NULL OR CONVERT(DATE,@FECHANAC) > DATEADD(YEAR,-18,CONVERT(DATE,GETDATE()))
        THROW 51010, 'El cliente debe tener por lo menos 18 años.', 1;
    IF @GENERO IS NULL OR @GENERO NOT IN ('F','M')
        THROW 51011, 'El género debe ser F o M.', 1;
    IF @CLAVE IS NULL
    BEGIN
        INSERT dbo.clientes(appaterno,apmaterno,nombre,fechanac,genero,domicilio,telefono,email)
        VALUES(@APPATERNO,@APMATERNO,@NOMBRE,@FECHANAC,@GENERO,@DOMICILIO,@TELEFONO,@EMAIL);
        SET @CLAVE=CONVERT(INT,SCOPE_IDENTITY());
    END
    ELSE
    BEGIN
        UPDATE dbo.clientes
        SET appaterno=@APPATERNO,apmaterno=@APMATERNO,nombre=@NOMBRE,
            fechanac=@FECHANAC,genero=@GENERO,domicilio=@DOMICILIO,
            telefono=@TELEFONO,email=@EMAIL
        WHERE clave=@CLAVE;
        IF @@ROWCOUNT=0 THROW 51012, 'El cliente no existe.', 1;
    END
END;
GO
CREATE OR ALTER PROCEDURE dbo.ABRIR_CUENTA
    @NUMCTA CHAR(12), @CLIENTE INT, @NUMSUC SMALLINT
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    BEGIN TRY
        BEGIN TRANSACTION;
        IF NOT EXISTS(SELECT 1 FROM dbo.clientes WITH (UPDLOCK,HOLDLOCK) WHERE clave=@CLIENTE)
            THROW 51020, 'El cliente no existe.', 1;
        IF NOT EXISTS(SELECT 1 FROM dbo.sucursales WHERE numsuc=@NUMSUC)
            THROW 51021, 'La sucursal no existe.', 1;
        IF EXISTS(SELECT 1 FROM dbo.cuentas WHERE cliente=@CLIENTE)
            THROW 51022, 'El cliente ya tiene una cuenta.', 1;
        INSERT dbo.cuentas(numcta,cliente,numsuc) VALUES(@NUMCTA,@CLIENTE,@NUMSUC);
        INSERT dbo.cuentasaldo(numcta,saldo) VALUES(@NUMCTA,0);
        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO
CREATE OR ALTER PROCEDURE dbo.DEPOSITAR
    @NUMCTA CHAR(12), @MONTO MONEY
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @MONTO IS NULL OR @MONTO<=0 THROW 51030,'El monto debe ser positivo.',1;
    BEGIN TRY
        BEGIN TRANSACTION;
        UPDATE dbo.cuentasaldo SET saldo=saldo+@MONTO WHERE numcta=@NUMCTA;
        IF @@ROWCOUNT=0 THROW 51031,'La cuenta no existe.',1;
        INSERT dbo.movimientos(numcta,tipomov,monto) VALUES(@NUMCTA,'D',@MONTO);
        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO
CREATE OR ALTER PROCEDURE dbo.RETIRAR
    @NUMCTA CHAR(12), @MONTO MONEY
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @MONTO IS NULL OR @MONTO<=0 THROW 51040,'El monto debe ser positivo.',1;
    BEGIN TRY
        BEGIN TRANSACTION;
        UPDATE dbo.cuentasaldo SET saldo=saldo-@MONTO
        WHERE numcta=@NUMCTA AND saldo>=@MONTO;
        IF @@ROWCOUNT=0 THROW 51041,'Cuenta inexistente o saldo insuficiente.',1;
        INSERT dbo.movimientos(numcta,tipomov,monto) VALUES(@NUMCTA,'R',@MONTO);
        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO
CREATE OR ALTER PROCEDURE dbo.TRANSFERIR_REGISTRANDO
    @ORIGEN CHAR(12), @DESTINO CHAR(12), @MONTO MONEY
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @MONTO IS NULL OR @MONTO<=0 THROW 51050,'El monto debe ser positivo.',1;
    IF @ORIGEN=@DESTINO THROW 51051,'Las cuentas deben ser distintas.',1;
    BEGIN TRY
        BEGIN TRANSACTION;
        DECLARE @PRIMERA CHAR(12)=CASE WHEN @ORIGEN<@DESTINO THEN @ORIGEN ELSE @DESTINO END;
        DECLARE @SEGUNDA CHAR(12)=CASE WHEN @ORIGEN<@DESTINO THEN @DESTINO ELSE @ORIGEN END;
        DECLARE @SALDO MONEY;
        SELECT @SALDO=saldo FROM dbo.cuentasaldo WITH(UPDLOCK,HOLDLOCK) WHERE numcta=@PRIMERA;
        IF @SALDO IS NULL THROW 51052,'Una cuenta no existe.',1;
        SET @SALDO=NULL;
        SELECT @SALDO=saldo FROM dbo.cuentasaldo WITH(UPDLOCK,HOLDLOCK) WHERE numcta=@SEGUNDA;
        IF @SALDO IS NULL THROW 51052,'Una cuenta no existe.',1;
        UPDATE dbo.cuentasaldo SET saldo=saldo-@MONTO
        WHERE numcta=@ORIGEN AND saldo>=@MONTO;
        IF @@ROWCOUNT=0 THROW 51053,'Saldo insuficiente.',1;
        UPDATE dbo.cuentasaldo SET saldo=saldo+@MONTO WHERE numcta=@DESTINO;
        INSERT dbo.movimientos(numcta,tipomov,monto)
        VALUES(@ORIGEN,'R',@MONTO),(@DESTINO,'D',@MONTO);
        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF XACT_STATE()<>0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END;
GO
CREATE OR ALTER TRIGGER dbo.TR_CUENTAS_BAJA ON dbo.cuentas
INSTEAD OF DELETE
AS
BEGIN
    SET NOCOUNT ON;
    IF NOT EXISTS(SELECT 1 FROM deleted) RETURN;
    IF EXISTS(SELECT 1 FROM deleted WHERE CONVERT(DATE,fechaap)>DATEADD(DAY,-90,CONVERT(DATE,GETDATE())))
        THROW 51060,'La cuenta debe tener 90 días naturales de antigüedad.',1;
    IF EXISTS(SELECT 1 FROM deleted d JOIN dbo.cuentasaldo s ON s.numcta=d.numcta
              WHERE s.saldo<>0)
        THROW 51061,'La cuenta debe tener saldo cero.',1;
    IF EXISTS(SELECT 1 FROM deleted d JOIN dbo.movimientos m ON m.numcta=d.numcta)
        THROW 51062,'La cuenta no debe tener movimientos.',1;
    IF EXISTS(SELECT 1 FROM deleted d LEFT JOIN dbo.cuentasaldo s ON s.numcta=d.numcta
              WHERE s.numcta IS NULL)
        THROW 51063,'La cuenta no tiene registro de saldo.',1;
    INSERT dbo.cuentas_baja(numcta,cliente,numsuc,fechaap,fechabaja)
    SELECT numcta,cliente,numsuc,fechaap,SYSDATETIME() FROM deleted;
    DELETE s FROM dbo.cuentasaldo s JOIN deleted d ON d.numcta=s.numcta;
    DELETE c FROM dbo.cuentas c JOIN deleted d ON d.numcta=c.numcta;
END;
GO
