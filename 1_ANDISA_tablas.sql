/* =====================================================================
   ANDISA - Renta de vehículos
   SCRIPT 1 DE 5: Base de datos y tablas
   ===================================================================== */
USE master;
GO

IF NOT EXISTS (SELECT * FROM sys.databases WHERE name = 'ANDISA')
    CREATE DATABASE ANDISA;
GO

USE ANDISA;
GO

CREATE TABLE clientes (
    clave INT NOT NULL IDENTITY(1,1),
    appaterno VARCHAR(15) NOT NULL,
    apmaterno VARCHAR(15) NOT NULL DEFAULT '',
    nombre VARCHAR(20) NOT NULL,
    nomcompleto AS (RTRIM(LTRIM(nombre)) + ' ' + RTRIM(LTRIM(appaterno)) + ' ' + RTRIM(LTRIM(apmaterno))),
    fechanac SMALLDATETIME NOT NULL,
    edad AS (DATEDIFF(DAY, fechanac, GETDATE()) / 365),
    genero CHAR(1) NOT NULL,
    licencia VARCHAR(20) NOT NULL,
    domicilio VARCHAR(50) NOT NULL,
    telefono VARCHAR(15) NOT NULL DEFAULT '',
    email VARCHAR(30) NULL,
    CONSTRAINT pk_clientes PRIMARY KEY (clave),
    CONSTRAINT uq_clientes_licencia UNIQUE (licencia)
);

CREATE TABLE sucursales (
    numsuc SMALLINT NOT NULL DEFAULT 0,
    descrip VARCHAR(35) NOT NULL,
    domicilio VARCHAR(50) NOT NULL,
    telefono VARCHAR(15) NOT NULL,
    CONSTRAINT pk_sucursales PRIMARY KEY (numsuc)
);

CREATE TABLE categorias_vehiculo (
    idcat SMALLINT NOT NULL IDENTITY(1,1),
    nombre_cat VARCHAR(25) NOT NULL,
    tarifa_dia MONEY NOT NULL,
    CONSTRAINT pk_categorias_vehiculo PRIMARY KEY (idcat),
    CONSTRAINT ck_categorias_tarifa CHECK (tarifa_dia > 0)
);

CREATE TABLE empleados (
    clave INT NOT NULL IDENTITY(1,1),
    appaterno VARCHAR(15) NOT NULL,
    apmaterno VARCHAR(15) NOT NULL DEFAULT '',
    nombre VARCHAR(20) NOT NULL,
    nomcompleto AS (RTRIM(LTRIM(nombre)) + ' ' + RTRIM(LTRIM(appaterno)) + ' ' + RTRIM(LTRIM(apmaterno))),
    puesto VARCHAR(25) NOT NULL,
    activo BIT NOT NULL DEFAULT 1,
    CONSTRAINT pk_empleados PRIMARY KEY (clave)
);

CREATE TABLE vehiculos (
    numeco VARCHAR(12) NOT NULL,
    numsuc SMALLINT NOT NULL,
    idcat SMALLINT NOT NULL,
    marca VARCHAR(20) NOT NULL,
    modelo VARCHAR(20) NOT NULL,
    anio SMALLINT NOT NULL,
    placas VARCHAR(12) NOT NULL,
    CONSTRAINT pk_vehiculos PRIMARY KEY (numeco),
    CONSTRAINT uq_vehiculos_placas UNIQUE (placas),
    CONSTRAINT fk_vehiculos_sucursales FOREIGN KEY (numsuc) REFERENCES sucursales (numsuc)
        ON DELETE NO ACTION ON UPDATE CASCADE,
    CONSTRAINT fk_vehiculos_categorias FOREIGN KEY (idcat) REFERENCES categorias_vehiculo (idcat)
        ON DELETE NO ACTION ON UPDATE CASCADE
);

-- Estado operativo y saldo/adeudo acumulado por vehículo (análogo a cuentasaldo)
CREATE TABLE vehiculo_estado (
    numeco VARCHAR(12) NOT NULL,
    estatus CHAR(1) NOT NULL DEFAULT 'D', -- D: Disponible, R: Rentado, M: Mantenimiento
    saldo_pendiente MONEY NOT NULL DEFAULT 0,
    CONSTRAINT pk_vehiculo_estado PRIMARY KEY (numeco),
    CONSTRAINT fk_vehiculo_estado_vehiculos FOREIGN KEY (numeco) REFERENCES vehiculos (numeco)
        ON DELETE CASCADE ON UPDATE CASCADE,
    CONSTRAINT ck_vehiculo_estado_estatus CHECK (estatus IN ('D', 'R', 'M')),
    CONSTRAINT ck_vehiculo_estado_saldo CHECK (saldo_pendiente >= 0)
);

CREATE TABLE contratos_renta (
    numcontrato INT NOT NULL IDENTITY(1,1),
    cliente INT NOT NULL,
    empleado INT NOT NULL,
    numsuc SMALLINT NOT NULL,
    numeco VARCHAR(12) NOT NULL,
    fechaini SMALLDATETIME NOT NULL DEFAULT GETDATE(),
    fechafin SMALLDATETIME NOT NULL,
    tarifa_dia MONEY NOT NULL,
    estatus CHAR(1) NOT NULL DEFAULT 'A', -- A: Activa, C: Cerrada
    CONSTRAINT pk_contratos_renta PRIMARY KEY (numcontrato),
    CONSTRAINT fk_contratos_clientes FOREIGN KEY (cliente) REFERENCES clientes (clave)
        ON DELETE NO ACTION ON UPDATE CASCADE,
    CONSTRAINT fk_contratos_empleados FOREIGN KEY (empleado) REFERENCES empleados (clave)
        ON DELETE NO ACTION ON UPDATE CASCADE,
    CONSTRAINT fk_contratos_sucursales FOREIGN KEY (numsuc) REFERENCES sucursales (numsuc)
        ON DELETE NO ACTION ON UPDATE NO ACTION,
    CONSTRAINT fk_contratos_vehiculos FOREIGN KEY (numeco) REFERENCES vehiculos (numeco)
        ON DELETE NO ACTION ON UPDATE NO ACTION,
    CONSTRAINT ck_contratos_fechas CHECK (fechafin >= fechaini),
    CONSTRAINT ck_contratos_tarifa CHECK (tarifa_dia > 0),
    CONSTRAINT ck_contratos_estatus CHECK (estatus IN ('A', 'C'))
);

-- Movimientos del contrato: C = Cargo/Renta, P = Pago/Abono, M = Multa/Penalización
CREATE TABLE movimientos_renta (
    numcontrato INT NOT NULL,
    nummov BIGINT NOT NULL IDENTITY(1,1),
    fechamov SMALLDATETIME NOT NULL DEFAULT GETDATE(),
    tipomov CHAR(1) NOT NULL DEFAULT 'C',
    monto MONEY NOT NULL,
    CONSTRAINT pk_movimientos_renta PRIMARY KEY (numcontrato, nummov),
    CONSTRAINT fk_movimientos_contratos FOREIGN KEY (numcontrato) REFERENCES contratos_renta (numcontrato)
        ON DELETE NO ACTION ON UPDATE CASCADE,
    CONSTRAINT ck_movimientos_renta_tipo CHECK (tipomov IN ('C', 'P', 'M')),
    CONSTRAINT ck_movimientos_renta_monto CHECK (monto > 0)
);

CREATE TABLE devoluciones (
    numcontrato INT NOT NULL,
    fechadev SMALLDATETIME NOT NULL DEFAULT GETDATE(),
    km_entrada INT NOT NULL,
    condicion VARCHAR(30) NOT NULL DEFAULT 'BUENA',
    cargo_extra MONEY NOT NULL DEFAULT 0,
    observaciones VARCHAR(100) NULL,
    CONSTRAINT pk_devoluciones PRIMARY KEY (numcontrato),
    CONSTRAINT fk_devoluciones_contratos FOREIGN KEY (numcontrato) REFERENCES contratos_renta (numcontrato)
        ON DELETE NO ACTION ON UPDATE CASCADE,
    CONSTRAINT ck_devoluciones_km CHECK (km_entrada >= 0),
    CONSTRAINT ck_devoluciones_cargo CHECK (cargo_extra >= 0)
);

CREATE TABLE mantenimientos (
    idmanto INT NOT NULL IDENTITY(1,1),
    numeco VARCHAR(12) NOT NULL,
    fechaini SMALLDATETIME NOT NULL DEFAULT GETDATE(),
    fechafin SMALLDATETIME NULL,
    descripcion VARCHAR(80) NOT NULL,
    costo MONEY NOT NULL DEFAULT 0,
    CONSTRAINT pk_mantenimientos PRIMARY KEY (idmanto),
    CONSTRAINT fk_mantenimientos_vehiculos FOREIGN KEY (numeco) REFERENCES vehiculos (numeco)
        ON DELETE NO ACTION ON UPDATE CASCADE,
    CONSTRAINT ck_mantenimientos_costo CHECK (costo >= 0)
);

-- Bitácora de cambios (incluye el usuario que realizó la acción)
CREATE TABLE auditoria_cambios (
    idaudit INT NOT NULL IDENTITY(1,1),
    tabla_afectada VARCHAR(30) NOT NULL,
    accion VARCHAR(15) NOT NULL,
    referencia VARCHAR(40) NOT NULL,
    fecha_reg SMALLDATETIME NOT NULL DEFAULT GETDATE(),
    usuario VARCHAR(128) NOT NULL CONSTRAINT df_auditoria_usuario DEFAULT SUSER_SNAME(),
    CONSTRAINT pk_auditoria_cambios PRIMARY KEY (idaudit)
);
GO
