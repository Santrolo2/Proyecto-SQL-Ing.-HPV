
-- =============================================
-- 3. VISTA Y FUNCIÓN DEFINIDA POR EL USUARIO
-- =============================================


CREATE VIEW vcontratos AS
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

CREATE FUNCTION REPOMOVCONTRATO (@NUMCONTRATO INT)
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
