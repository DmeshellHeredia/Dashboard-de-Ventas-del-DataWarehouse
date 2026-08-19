-- Script 03: Tablas analíticas (datos limpios y transformados)
-- Base de datos: ventas_analitico

USE ventas_analitico;

-- Dimensión Clientes
CREATE TABLE IF NOT EXISTS dim_clientes (
    cliente_id   INT          NOT NULL,
    nombre       VARCHAR(100) NOT NULL,
    apellido     VARCHAR(100) NOT NULL,
    nombre_completo VARCHAR(201) GENERATED ALWAYS AS (CONCAT(nombre, ' ', apellido)) STORED,
    correo       VARCHAR(200),
    telefono     VARCHAR(50),
    ciudad       VARCHAR(100),
    pais         VARCHAR(100),
    fecha_carga  DATETIME     NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (cliente_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Dimensión Productos
CREATE TABLE IF NOT EXISTS dim_productos (
    producto_id     INT            NOT NULL,
    nombre_producto VARCHAR(200)   NOT NULL,
    categoria       VARCHAR(100)   NOT NULL,
    precio          DECIMAL(12,2)  NOT NULL,
    existencias     INT            NOT NULL DEFAULT 0,
    fecha_carga     DATETIME       NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (producto_id),
    INDEX idx_categoria (categoria)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Dimensión Tiempo (calendario para análisis por día / mes / trimestre / año)
-- Clave subrogada entera con formato AAAAMMDD (ej. 2024-01-15 -> 20240115).
CREATE TABLE IF NOT EXISTS dim_tiempo (
    fecha_id    INT          NOT NULL,          -- AAAAMMDD
    fecha       DATE         NOT NULL,
    anio        SMALLINT     NOT NULL,
    trimestre   TINYINT      NOT NULL,          -- 1..4
    mes         TINYINT      NOT NULL,          -- 1..12
    nombre_mes  VARCHAR(15)  NOT NULL,          -- Enero, Febrero, ...
    dia         TINYINT      NOT NULL,          -- 1..31
    dia_semana  TINYINT      NOT NULL,          -- 1=Lunes .. 7=Domingo (ISO-8601)
    nombre_dia  VARCHAR(15)  NOT NULL,          -- Lunes, Martes, ...
    PRIMARY KEY (fecha_id),
    INDEX idx_anio_mes  (anio, mes),
    INDEX idx_trimestre (anio, trimestre)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Tabla de Órdenes
CREATE TABLE IF NOT EXISTS fact_ordenes (
    orden_id    INT         NOT NULL,
    cliente_id  INT         NOT NULL,
    fecha_id    INT         NOT NULL,           -- FK a dim_tiempo (AAAAMMDD)
    fecha_orden DATE        NOT NULL,
    estado      VARCHAR(50) NOT NULL,
    fecha_carga DATETIME    NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (orden_id),
    INDEX idx_cliente  (cliente_id),
    INDEX idx_fecha    (fecha_orden),
    INDEX idx_fecha_id (fecha_id),
    INDEX idx_estado   (estado),
    CONSTRAINT fk_orden_cliente FOREIGN KEY (cliente_id) REFERENCES dim_clientes(cliente_id),
    CONSTRAINT fk_orden_tiempo  FOREIGN KEY (fecha_id)   REFERENCES dim_tiempo(fecha_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Tabla Hechos: Detalle de Órdenes (con Total calculado)
CREATE TABLE IF NOT EXISTS fact_detalle_ordenes (
    id           INT            NOT NULL AUTO_INCREMENT,
    orden_id     INT            NOT NULL,
    producto_id  INT            NOT NULL,
    cantidad     INT            NOT NULL,
    precio_unit  DECIMAL(12,2)  NOT NULL,
    -- El total NO se almacena manualmente: la BD lo calcula siempre como
    -- cantidad * precio_unit. Garantiza la regla de negocio a nivel de motor
    -- e impide que un total incorrecto entre por error.
    total        DECIMAL(14,2)  GENERATED ALWAYS AS (cantidad * precio_unit) STORED,
    fecha_carga  DATETIME       NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (id),
    INDEX idx_orden    (orden_id),
    INDEX idx_producto (producto_id),
    CONSTRAINT fk_detalle_orden    FOREIGN KEY (orden_id)    REFERENCES fact_ordenes(orden_id),
    CONSTRAINT fk_detalle_producto FOREIGN KEY (producto_id) REFERENCES dim_productos(producto_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

SELECT 'Tablas analíticas creadas exitosamente.' AS Mensaje;
