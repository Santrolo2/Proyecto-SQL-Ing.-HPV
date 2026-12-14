/* =====================================================================
   ANDISA - Renta de vehículos
   SCRIPT 4 DE 5: Datos de prueba
   (requiere haber ejecutado antes los scripts 1, 2 y 3)
   ===================================================================== */
USE ANDISA;
GO

INSERT INTO sucursales (numsuc, descrip, domicilio, telefono) VALUES
(101, 'NORTE', 'REFORMA #4120', '867-710-1122'),
(102, 'CENTRO', 'GUERRERO #1510', '867-712-3344'),
(103, 'SUR', 'CARRETERA NACIONAL #890', '867-715-5566');

INSERT INTO categorias_vehiculo (nombre_cat, tarifa_dia) VALUES
('COMPACTO', 550.00),
('SEDAN', 750.00),
('SUV', 1100.00);

INSERT INTO empleados (appaterno, apmaterno, nombre, puesto, activo) VALUES
('GARCIA', 'LOPEZ', 'CARLOS', 'EJECUTIVO MOSTRADOR', 1),
('HERNANDEZ', 'RUIZ', 'MARIANA', 'SUPERVISORA', 1);

INSERT INTO clientes (appaterno, apmaterno, nombre, fechanac, genero, licencia, domicilio, telefono, email) VALUES
('ALVAREZ', 'CUEVAS', 'JUAN CARLOS', '1995-03-14', 'M', 'LIC-NL-1001', 'GUERRERO #2421', '867-148-8745', 'juancarlos@correo.com'),
('VILLARREAL', 'MARTINEZ', 'SILVIA', '1998-08-29', 'F', 'LIC-NL-1002', 'SOLARES #38', '867-130-5566', 'silvia@trabajo.org'),
('RENTERIA', 'ACOSTA', 'JOSE LUIS', '1990-02-10', 'M', 'LIC-NL-1003', 'FUNDADORES #564', '867-144-1546', 'pepe@correo.com');

-- El trigger TR_VEHICULOS1 crea automáticamente el registro en vehiculo_estado
INSERT INTO vehiculos (numeco, numsuc, idcat, marca, modelo, anio, placas) VALUES
('ECO-01', 101, 1, 'NISSAN', 'VERSA', 2023, 'RTA-101A'),
('ECO-02', 101, 2, 'TOYOTA', 'COROLLA', 2024, 'RTA-102B'),
('ECO-03', 102, 3, 'KIA', 'SPORTAGE', 2023, 'RTA-103C');
GO
