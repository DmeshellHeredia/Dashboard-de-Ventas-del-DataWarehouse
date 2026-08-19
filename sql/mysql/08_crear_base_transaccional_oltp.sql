-- Script 08: Base de Datos TRANSACCIONAL (OLTP)  —  ventas_oltp
-- Esta es la base de datos de ORIGEN del sistema: el modelo OLTP
-- (Online Transaction Processing) donde el negocio registra su operación
-- diaria (clientes, productos, órdenes). Está NORMALIZADA en 3FN, con
-- tablas de catálogo (lookup) y claves foráneas que garantizan la
-- integridad referencial.
--
-- FLUJO DE DATOS COMPLETO:
--
--   ventas_oltp (OLTP, 3FN)  →  ventas_staging  →  ventas_analitico (estrella)
--   [transaccional / origen]    [aterrizaje]       [analítico / DW]
--
-- ORDEN DE EJECUCIÓN:
--   Aunque conceptualmente es el ORIGEN del flujo, este script se ejecuta
--   DESPUÉS de 01_crear_schema.sql, porque la sección de permisos del final
--   necesita que el usuario 'etl_usuario' ya exista.
--
-- Ejecutar como root en MySQL Workbench (localhost:3306).

CREATE DATABASE IF NOT EXISTS ventas_oltp
    CHARACTER SET utf8mb4
    COLLATE utf8mb4_unicode_ci;

USE ventas_oltp;

-- -----------------------------------------------------------------------------
-- TABLAS DE CATÁLOGO (lookup)  —  eliminan la redundancia de los CSV planos.
-- En los CSV, "Category", "City", "Country" y "Status" eran texto repetido;
-- aquí se convierten en entidades propias referenciadas por FK.
-- -----------------------------------------------------------------------------

-- Países
CREATE TABLE IF NOT EXISTS paises (
    pais_id   INT          NOT NULL AUTO_INCREMENT,
    nombre    VARCHAR(100) NOT NULL,
    PRIMARY KEY (pais_id),
    UNIQUE KEY uq_pais_nombre (nombre)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Ciudades (cada ciudad pertenece a un país)
CREATE TABLE IF NOT EXISTS ciudades (
    ciudad_id INT          NOT NULL AUTO_INCREMENT,
    nombre    VARCHAR(100) NOT NULL,
    pais_id   INT          NOT NULL,
    PRIMARY KEY (ciudad_id),
    UNIQUE KEY uq_ciudad_pais (nombre, pais_id),
    INDEX idx_ciudad_pais (pais_id),
    CONSTRAINT fk_ciudad_pais FOREIGN KEY (pais_id)
        REFERENCES paises (pais_id)
        ON UPDATE CASCADE ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Categorías de producto
CREATE TABLE IF NOT EXISTS categorias (
    categoria_id INT          NOT NULL AUTO_INCREMENT,
    nombre       VARCHAR(100) NOT NULL,
    PRIMARY KEY (categoria_id),
    UNIQUE KEY uq_categoria_nombre (nombre)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Estados posibles de una orden (Shipped, Delivered, Pending, Cancelled...)
CREATE TABLE IF NOT EXISTS estados_orden (
    estado_id INT         NOT NULL AUTO_INCREMENT,
    nombre    VARCHAR(50) NOT NULL,
    PRIMARY KEY (estado_id),
    UNIQUE KEY uq_estado_nombre (nombre)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Fuentes de datos: identifica DE DÓNDE proviene cada registro
-- (CSV de la sucursal principal, API REST, base externa, etc.).
-- Modela explícitamente la entidad "fuentes de datos" del enunciado.
CREATE TABLE IF NOT EXISTS fuentes_datos (
    fuente_id   INT          NOT NULL AUTO_INCREMENT,
    nombre      VARCHAR(100) NOT NULL,
    tipo        VARCHAR(50)  NOT NULL,            -- CSV | API_REST | BD_EXTERNA | MANUAL
    descripcion VARCHAR(255),
    PRIMARY KEY (fuente_id),
    UNIQUE KEY uq_fuente_nombre (nombre)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- -----------------------------------------------------------------------------
-- ENTIDADES PRINCIPALES (transaccionales)
-- -----------------------------------------------------------------------------

-- Clientes (la ciudad se referencia por FK, no se repite el texto)
CREATE TABLE IF NOT EXISTS clientes (
    cliente_id   INT          NOT NULL AUTO_INCREMENT,
    nombre       VARCHAR(100) NOT NULL,
    apellido     VARCHAR(100) NOT NULL,
    correo       VARCHAR(200),
    telefono     VARCHAR(50),
    ciudad_id    INT,
    fuente_id    INT,
    fecha_registro DATETIME   NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (cliente_id),
    -- correo indexado pero NO único: los datos de origen traen unos pocos
    -- correos repetidos y no se quiere descartar clientes por eso.
    INDEX idx_cliente_correo (correo),
    INDEX idx_cliente_ciudad (ciudad_id),
    INDEX idx_cliente_fuente (fuente_id),
    CONSTRAINT fk_cliente_ciudad FOREIGN KEY (ciudad_id)
        REFERENCES ciudades (ciudad_id)
        ON UPDATE CASCADE ON DELETE SET NULL,
    CONSTRAINT fk_cliente_fuente FOREIGN KEY (fuente_id)
        REFERENCES fuentes_datos (fuente_id)
        ON UPDATE CASCADE ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Productos (la categoría se referencia por FK)
CREATE TABLE IF NOT EXISTS productos (
    producto_id     INT            NOT NULL AUTO_INCREMENT,
    nombre_producto VARCHAR(200)   NOT NULL,
    categoria_id    INT            NOT NULL,
    precio          DECIMAL(12,2)  NOT NULL,
    existencias     INT            NOT NULL DEFAULT 0,
    fuente_id       INT,
    PRIMARY KEY (producto_id),
    INDEX idx_producto_categoria (categoria_id),
    INDEX idx_producto_fuente (fuente_id),
    CONSTRAINT chk_producto_precio CHECK (precio >= 0),
    CONSTRAINT chk_producto_stock  CHECK (existencias >= 0),
    CONSTRAINT fk_producto_categoria FOREIGN KEY (categoria_id)
        REFERENCES categorias (categoria_id)
        ON UPDATE CASCADE ON DELETE RESTRICT,
    CONSTRAINT fk_producto_fuente FOREIGN KEY (fuente_id)
        REFERENCES fuentes_datos (fuente_id)
        ON UPDATE CASCADE ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Órdenes (cabecera): quién compró, cuándo y en qué estado está
CREATE TABLE IF NOT EXISTS ordenes (
    orden_id    INT      NOT NULL AUTO_INCREMENT,
    cliente_id  INT      NOT NULL,
    fecha_orden DATE     NOT NULL,
    estado_id   INT      NOT NULL,
    fuente_id   INT,
    PRIMARY KEY (orden_id),
    INDEX idx_orden_cliente (cliente_id),
    INDEX idx_orden_estado  (estado_id),
    INDEX idx_orden_fecha   (fecha_orden),
    CONSTRAINT fk_orden_cliente FOREIGN KEY (cliente_id)
        REFERENCES clientes (cliente_id)
        ON UPDATE CASCADE ON DELETE RESTRICT,
    CONSTRAINT fk_orden_estado FOREIGN KEY (estado_id)
        REFERENCES estados_orden (estado_id)
        ON UPDATE CASCADE ON DELETE RESTRICT,
    CONSTRAINT fk_orden_fuente FOREIGN KEY (fuente_id)
        REFERENCES fuentes_datos (fuente_id)
        ON UPDATE CASCADE ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Detalle de órdenes (líneas): cada producto dentro de una orden.
-- precio_unit es el precio AL MOMENTO DE LA VENTA (snapshot transaccional).
-- total es columna generada para garantizar total = cantidad * precio_unit.
CREATE TABLE IF NOT EXISTS detalle_ordenes (
    detalle_id  INT            NOT NULL AUTO_INCREMENT,
    orden_id    INT            NOT NULL,
    producto_id INT            NOT NULL,
    cantidad    INT            NOT NULL,
    precio_unit DECIMAL(12,2)  NOT NULL,
    total       DECIMAL(14,2)  GENERATED ALWAYS AS (cantidad * precio_unit) STORED,
    PRIMARY KEY (detalle_id),
    -- Una orden puede tener más de una línea del mismo producto, igual que
    -- en los datos de origen; por eso (orden_id, producto_id) no es único.
    INDEX idx_detalle_orden    (orden_id),
    INDEX idx_detalle_producto (producto_id),
    CONSTRAINT chk_detalle_cantidad CHECK (cantidad > 0),
    CONSTRAINT chk_detalle_precio   CHECK (precio_unit >= 0),
    CONSTRAINT fk_detalle_orden FOREIGN KEY (orden_id)
        REFERENCES ordenes (orden_id)
        ON UPDATE CASCADE ON DELETE CASCADE,
    CONSTRAINT fk_detalle_producto FOREIGN KEY (producto_id)
        REFERENCES productos (producto_id)
        ON UPDATE CASCADE ON DELETE RESTRICT
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- =============================================================================
-- NOTA: Este script crea SOLO la estructura (sin datos de ejemplo).
-- Los datos reales se cargan desde los CSV con el sembrador:
--   appsettings.json → "SembrarOltpDesdeCsv": true  (ver SembradorOltp).
-- El sembrador hace TRUNCATE y carga clientes, productos, órdenes y detalle
-- normalizando los catálogos (paises, ciudades, categorias, estados_orden).
-- =============================================================================

-- =============================================================================
-- PERMISOS — Requiere que 'etl_usuario' ya exista (creado en 01_crear_schema.sql).
-- En operación normal el ETL solo LEE el OLTP, pero el sembrado inicial
-- (SembradorOltp, que carga los CSV reales aquí) necesita escribir y
-- TRUNCATE. DROP es requerido por MySQL 8 para TRUNCATE TABLE.
-- =============================================================================
GRANT SELECT, INSERT, UPDATE, DELETE, DROP ON ventas_oltp.* TO 'etl_usuario'@'localhost';
FLUSH PRIVILEGES;

SELECT 'Estructura de la base transaccional OLTP (ventas_oltp) creada. Cargar datos con el sembrador.' AS Mensaje;
