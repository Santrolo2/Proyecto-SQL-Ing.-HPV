-- Datos ficticios adicionales para ANDISA.
-- Ejecutar despues de instalar tablas, vistas, procedimiento y triggers.
-- Repetible: identifica los registros de ejemplo por claves propias.
USE ANDISA;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID('dbo.REGISTRAR_RENTA', 'P') IS NULL
    THROW 51030, 'Instala el procedimiento REGISTRAR_RENTA antes de cargar estos datos.', 1;
IF OBJECT_ID('dbo.TR_CONTRATOS1', 'TR') IS NULL
    THROW 51031, 'Instala los triggers de ANDISA antes de cargar estos datos.', 1;

BEGIN TRY
    BEGIN TRANSACTION;

    INSERT dbo.sucursales(numsuc, descrip, domicilio, telefono)
    SELECT d.numsuc, d.descrip, d.domicilio, d.telefono
    FROM (VALUES
        (201, 'AEROPUERTO', 'BLVD AEROPUERTO #120', '867-720-2001'),
        (202, 'UNIVERSIDAD', 'AV UNIVERSIDAD #340', '867-720-2002'),
        (203, 'ORIENTE', 'AV TECNOLOGICO #815', '867-720-2003'),
        (204, 'PONIENTE', 'CALLE ROBLES #72', '867-720-2004'),
        (205, 'INDUSTRIAL', 'PARQUE INDUSTRIAL #19', '867-720-2005')
    ) d(numsuc, descrip, domicilio, telefono)
    WHERE NOT EXISTS (SELECT 1 FROM dbo.sucursales s WHERE s.numsuc = d.numsuc);

    INSERT dbo.categorias_vehiculo(nombre_cat, tarifa_dia)
    SELECT d.nombre_cat, d.tarifa_dia
    FROM (VALUES
        ('HATCHBACK', CONVERT(money, 620)),
        ('PICKUP', CONVERT(money, 1350)),
        ('MINIVAN', CONVERT(money, 1450)),
        ('ELECTRICO', CONVERT(money, 1600)),
        ('LUJO', CONVERT(money, 2100))
    ) d(nombre_cat, tarifa_dia)
    WHERE NOT EXISTS (SELECT 1 FROM dbo.categorias_vehiculo c WHERE c.nombre_cat = d.nombre_cat);

    INSERT dbo.empleados(appaterno, apmaterno, nombre, puesto, activo)
    SELECT d.appaterno, d.apmaterno, d.nombre, d.puesto, 1
    FROM (VALUES
        ('MORALES', 'SOTO', 'LUCIA', 'EJECUTIVA MOSTRADOR'),
        ('TREVIÑO', 'SALAS', 'DIEGO', 'ASESOR DE RENTA'),
        ('PEREZ', 'NAVA', 'ELENA', 'SUPERVISORA FLOTA'),
        ('CASTILLO', 'REYES', 'MATEO', 'EJECUTIVO MOSTRADOR'),
        ('RAMIREZ', 'VEGA', 'SOFIA', 'ASESORA DE RENTA')
    ) d(appaterno, apmaterno, nombre, puesto)
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.empleados e
        WHERE e.appaterno = d.appaterno AND e.apmaterno = d.apmaterno AND e.nombre = d.nombre
    );

    INSERT dbo.clientes(appaterno, apmaterno, nombre, fechanac, genero, licencia, domicilio, telefono, email)
    SELECT d.appaterno, d.apmaterno, d.nombre, d.fechanac, d.genero,
           d.licencia, d.domicilio, d.telefono, d.email
    FROM (VALUES
        ('NAVARRO', 'DIAZ', 'PAULA', CONVERT(smalldatetime, '1993-04-18'), 'F', 'LIC-NL-2001', 'AV OLIVOS #44', '867-131-2001', 'paula.navarro@ejemplo.mx'),
        ('SALINAS', 'ROCHA', 'IVAN', CONVERT(smalldatetime, '1988-11-07'), 'M', 'LIC-NL-2002', 'CALLE LAGO #18', '867-131-2002', 'ivan.salinas@ejemplo.mx'),
        ('FLORES', 'MEDINA', 'ANA', CONVERT(smalldatetime, '1996-06-22'), 'F', 'LIC-NL-2003', 'AV PINOS #237', '867-131-2003', 'ana.flores@ejemplo.mx'),
        ('CANTU', 'LOZANO', 'RAUL', CONVERT(smalldatetime, '1985-02-03'), 'M', 'LIC-NL-2004', 'CALLE SOL #89', '867-131-2004', 'raul.cantu@ejemplo.mx'),
        ('GONZALEZ', 'LARA', 'NORA', CONVERT(smalldatetime, '1991-09-14'), 'F', 'LIC-NL-2005', 'AV ROBLES #501', '867-131-2005', 'nora.gonzalez@ejemplo.mx')
    ) d(appaterno, apmaterno, nombre, fechanac, genero, licencia, domicilio, telefono, email)
    WHERE NOT EXISTS (SELECT 1 FROM dbo.clientes c WHERE c.licencia = d.licencia);

    -- TR_VEHICULOS1 crea automaticamente la fila correspondiente en vehiculo_estado.
    INSERT dbo.vehiculos(numeco, numsuc, idcat, marca, modelo, anio, placas)
    SELECT d.numeco, d.numsuc, c.idcat, d.marca, d.modelo, d.anio, d.placas
    FROM (VALUES
        ('ECO-20', 201, 'HATCHBACK', 'MAZDA', 'MAZDA2', 2024, 'RTA-220A'),
        ('ECO-21', 202, 'PICKUP', 'FORD', 'RANGER', 2023, 'RTA-221B'),
        ('ECO-22', 203, 'MINIVAN', 'HONDA', 'ODYSSEY', 2024, 'RTA-222C'),
        ('ECO-23', 204, 'ELECTRICO', 'NISSAN', 'LEAF', 2025, 'RTA-223D'),
        ('ECO-24', 205, 'LUJO', 'BMW', 'SERIE 3', 2024, 'RTA-224E')
    ) d(numeco, numsuc, categoria, marca, modelo, anio, placas)
    CROSS APPLY (SELECT TOP (1) idcat FROM dbo.categorias_vehiculo WHERE nombre_cat = d.categoria ORDER BY idcat) c
    WHERE NOT EXISTS (SELECT 1 FROM dbo.vehiculos v WHERE v.numeco = d.numeco);

    -- Cinco rentas de ejemplo, liquidadas y devueltas. Cada renta genera cargo y pago.
    DECLARE @rentas TABLE (
        numeco varchar(12), licencia varchar(20), empleado varchar(20),
        inicio smalldatetime, fin smalldatetime, km int
    );
    INSERT @rentas VALUES
        ('ECO-20', 'LIC-NL-2001', 'LUCIA', '2026-10-05', '2026-10-07', 12450),
        ('ECO-21', 'LIC-NL-2002', 'DIEGO', '2026-10-08', '2026-10-11', 18620),
        ('ECO-22', 'LIC-NL-2003', 'ELENA', '2026-10-14', '2026-10-16', 23180),
        ('ECO-23', 'LIC-NL-2004', 'MATEO', '2026-10-19', '2026-10-20', 9050),
        ('ECO-24', 'LIC-NL-2005', 'SOFIA', '2026-10-23', '2026-10-25', 15430);

    DECLARE @eco varchar(12), @licencia varchar(20), @nombre varchar(20),
            @inicio smalldatetime, @fin smalldatetime, @km int,
            @cliente int, @empleado int, @sucursal smallint,
            @pago money, @contrato int;
    DECLARE rentas CURSOR LOCAL FAST_FORWARD FOR
        SELECT numeco, licencia, empleado, inicio, fin, km FROM @rentas;
    OPEN rentas;
    FETCH NEXT FROM rentas INTO @eco, @licencia, @nombre, @inicio, @fin, @km;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        IF NOT EXISTS (
            SELECT 1 FROM dbo.contratos_renta
            WHERE numeco = @eco AND fechaini = @inicio AND fechafin = @fin
        )
        BEGIN
            SELECT @cliente = clave FROM dbo.clientes WHERE licencia = @licencia;
            SELECT TOP (1) @empleado = clave FROM dbo.empleados WHERE nombre = @nombre ORDER BY clave DESC;
            SELECT @sucursal = v.numsuc,
                   @pago = c.tarifa_dia * DATEDIFF(day, @inicio, @fin)
            FROM dbo.vehiculos v
            JOIN dbo.categorias_vehiculo c ON c.idcat = v.idcat
            WHERE v.numeco = @eco;
            IF @cliente IS NULL OR @empleado IS NULL OR @sucursal IS NULL OR @pago IS NULL
                THROW 51032, 'Faltan datos relacionados para una renta de ejemplo.', 1;

            EXEC dbo.REGISTRAR_RENTA @cliente, @empleado, @sucursal, @eco, @inicio, @fin, @pago;
            SELECT @contrato = MAX(numcontrato) FROM dbo.contratos_renta
            WHERE numeco = @eco AND fechaini = @inicio AND fechafin = @fin;
            INSERT dbo.devoluciones(numcontrato, fechadev, km_entrada, condicion, cargo_extra, observaciones)
            VALUES(@contrato, @fin, @km, 'BUENA', 0, 'Devolucion de ejemplo');
            UPDATE dbo.contratos_renta SET estatus = 'C' WHERE numcontrato = @contrato;
            UPDATE dbo.vehiculo_estado SET estatus = 'D'
            WHERE numeco = @eco AND saldo_pendiente = 0;
            IF @@ROWCOUNT <> 1
                THROW 51033, 'La renta de ejemplo no quedo liquidada.', 1;
        END;
        FETCH NEXT FROM rentas INTO @eco, @licencia, @nombre, @inicio, @fin, @km;
    END;
    CLOSE rentas;
    DEALLOCATE rentas;

    INSERT dbo.mantenimientos(numeco, fechaini, fechafin, descripcion, costo)
    SELECT d.numeco, d.fechaini, d.fechafin, d.descripcion, d.costo
    FROM (VALUES
        ('ECO-20', CONVERT(smalldatetime, '2026-11-02'), CONVERT(smalldatetime, '2026-11-02'), 'Cambio de aceite de ejemplo', CONVERT(money, 850)),
        ('ECO-21', CONVERT(smalldatetime, '2026-11-05'), CONVERT(smalldatetime, '2026-11-06'), 'Revision de frenos de ejemplo', CONVERT(money, 1200)),
        ('ECO-22', CONVERT(smalldatetime, '2026-11-12'), NULL, 'Inspeccion de aire acondicionado', CONVERT(money, 0)),
        ('ECO-23', CONVERT(smalldatetime, '2026-11-15'), NULL, 'Diagnostico de bateria', CONVERT(money, 0)),
        ('ECO-24', CONVERT(smalldatetime, '2026-11-18'), NULL, 'Revision general de suspension', CONVERT(money, 0))
    ) d(numeco, fechaini, fechafin, descripcion, costo)
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.mantenimientos m
        WHERE m.numeco = d.numeco AND m.descripcion = d.descripcion
    );

    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
