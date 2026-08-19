-- Script 02: Tablas de Staging (datos crudos sin transformar)
-- Base de datos: ventas_staging

USE ventas_staging;

-- Tabla staging para clientes (CustomerID→cliente_id, etc.)
CREATE TABLE IF NOT EXISTS stg_clientes (
    id               INT           NOT NULL AUTO_INCREMENT,
    cliente_id       INT,
    nombre           VARCHAR(100),
    apellido         VARCHAR(100),
    correo           VARCHAR(200),
    telefono         VARCHAR(50),
    ciudad           VARCHAR(100),
    pais             VARCHAR(100),
    archivo_origen   VARCHAR(255)  NOT NULL DEFAULT 'clientes.csv',
    fecha_carga      DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    estado_carga     VARCHAR(20)   NOT NULL DEFAULT 'CARGADO',
    error_detalle    TEXT,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Tabla staging para productos
CREATE TABLE IF NOT EXISTS stg_productos (
    id               INT           NOT NULL AUTO_INCREMENT,
    producto_id      INT,
    nombre_producto  VARCHAR(200),
    categoria        VARCHAR(100),
    precio           DECIMAL(12,2),
    existencias      INT,
    archivo_origen   VARCHAR(255)  NOT NULL DEFAULT 'productos.csv',
    fecha_carga      DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    estado_carga     VARCHAR(20)   NOT NULL DEFAULT 'CARGADO',
    error_detalle    TEXT,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Tabla staging para órdenes
CREATE TABLE IF NOT EXISTS stg_ordenes (
    id               INT           NOT NULL AUTO_INCREMENT,
    orden_id         INT,
    cliente_id       INT,
    fecha_orden      VARCHAR(50),   -- texto crudo; se parsea en transformación
    estado           VARCHAR(50),
    archivo_origen   VARCHAR(255)  NOT NULL DEFAULT 'ordenes.csv',
    fecha_carga      DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    estado_carga     VARCHAR(20)   NOT NULL DEFAULT 'CARGADO',
    error_detalle    TEXT,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Tabla staging para detalle de órdenes
CREATE TABLE IF NOT EXISTS stg_detalle_ordenes (
    id               INT           NOT NULL AUTO_INCREMENT,
    orden_id         INT,
    producto_id      INT,
    cantidad         INT,
    precio_total_csv DECIMAL(12,2), -- valor del CSV (puede ser incorrecto)
    archivo_origen   VARCHAR(255)  NOT NULL DEFAULT 'detalle_ordenes.csv',
    fecha_carga      DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    estado_carga     VARCHAR(20)   NOT NULL DEFAULT 'CARGADO',
    error_detalle    TEXT,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Tabla de control de ejecuciones ETL
CREATE TABLE IF NOT EXISTS ctrl_ejecuciones_etl (
    id                   INT          NOT NULL AUTO_INCREMENT,
    nombre_proceso       VARCHAR(100) NOT NULL,
    fecha_inicio         DATETIME     NOT NULL,
    fecha_fin            DATETIME,
    registros_leidos     INT          DEFAULT 0,
    registros_validos    INT          DEFAULT 0,
    registros_rechazados INT          DEFAULT 0,
    estado               VARCHAR(20)  NOT NULL DEFAULT 'EN_PROCESO',
    mensaje              TEXT,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

SELECT 'Tablas de staging creadas exitosamente.' AS Mensaje;
