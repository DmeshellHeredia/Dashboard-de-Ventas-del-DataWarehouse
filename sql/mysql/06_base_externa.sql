-- Script 06: Base de Datos Externa (Proveedor / Sucursal B)
-- Representa la base de datos de un proveedor o sucursal externo
-- que no forma parte del sistema principal. El ETL la consulta
-- para enriquecer el pipeline con ventas históricas adicionales.
--
-- Ejecutar en MySQL Workbench con la misma conexión que
-- ventas_staging y ventas_analitico (localhost:3306).

-- 1. Crear la base y otorgar permisos al usuario ETL
CREATE DATABASE IF NOT EXISTS ventas_externa
    CHARACTER SET utf8mb4
    COLLATE utf8mb4_unicode_ci;

-- El usuario etl_usuario solo necesita leer (SELECT) esta base
GRANT SELECT ON ventas_externa.* TO 'etl_usuario'@'localhost';
FLUSH PRIVILEGES;

USE ventas_externa;

-- 2. Tabla principal de ventas históricas
-- Estructura desnormalizada: cada fila es una línea de pedido
-- (un producto dentro de una orden). Una orden con múltiples
-- productos tiene múltiples filas con el mismo orden_id.
CREATE TABLE IF NOT EXISTS ventas_historicas_externas (
    id           INT           NOT NULL AUTO_INCREMENT,
    orden_id     INT           NOT NULL,
    cliente_id   INT           NOT NULL,
    producto_id  INT           NOT NULL,
    fecha_orden  DATE          NOT NULL,
    estado       VARCHAR(30)   NOT NULL,
    cantidad     INT           NOT NULL,
    precio_unit  DECIMAL(10,2) NOT NULL,
    total        DECIMAL(12,2) NOT NULL,   -- cantidad * precio_unit
    sucursal     VARCHAR(60)   NOT NULL,
    fecha_carga  DATETIME      NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (id),
    INDEX idx_orden_id    (orden_id),
    INDEX idx_cliente_id  (cliente_id),
    INDEX idx_producto_id (producto_id),
    INDEX idx_fecha_orden (fecha_orden)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- 3. Datos de ejemplo
-- IDs de orden:    80001 – 80018  (no colisionan con CSV ~1-50000)
-- IDs de cliente:  80001 – 80006  (no colisionan con CSV ~1-5000 ni API 90001+)
-- IDs de producto: 80001 – 80004  (no colisionan con CSV ~1-2000 ni API 90001+)
INSERT INTO ventas_historicas_externas
    (orden_id, cliente_id, producto_id, fecha_orden, estado, cantidad, precio_unit, total, sucursal)
VALUES
-- Sucursal B — Bogotá
(80001, 80001, 80001, '2024-01-08', 'Shipped',   2, 149.99,  299.98, 'Sucursal B — Bogotá'),
(80002, 80002, 80002, '2024-01-15', 'Shipped',   1,  89.99,   89.99, 'Sucursal B — Bogotá'),
(80003, 80001, 80003, '2024-02-03', 'Shipped',   3,  45.00,  135.00, 'Sucursal B — Bogotá'),
(80004, 80003, 80001, '2024-02-20', 'Pending',   1, 149.99,  149.99, 'Sucursal B — Bogotá'),
(80005, 80004, 80004, '2024-03-05', 'Shipped',   2,  74.50,  149.00, 'Sucursal B — Bogotá'),

-- Sucursal C — Lima
(80006, 80002, 80002, '2024-03-18', 'Shipped',   4,  89.99,  359.96, 'Sucursal C — Lima'),
(80007, 80005, 80001, '2024-04-02', 'Shipped',   1, 149.99,  149.99, 'Sucursal C — Lima'),
(80008, 80006, 80003, '2024-04-14', 'Cancelled', 2,  45.00,   90.00, 'Sucursal C — Lima'),
(80009, 80003, 80004, '2024-05-01', 'Shipped',   3,  74.50,  223.50, 'Sucursal C — Lima'),
(80010, 80001, 80002, '2024-05-22', 'Shipped',   2,  89.99,  179.98, 'Sucursal C — Lima'),

-- Sucursal D — Santiago
(80011, 80004, 80001, '2024-06-07', 'Shipped',   1, 149.99,  149.99, 'Sucursal D — Santiago'),
(80012, 80005, 80003, '2024-06-19', 'Pending',   5,  45.00,  225.00, 'Sucursal D — Santiago'),
(80013, 80006, 80004, '2024-07-03', 'Shipped',   2,  74.50,  149.00, 'Sucursal D — Santiago'),
(80014, 80002, 80001, '2024-07-25', 'Shipped',   1, 149.99,  149.99, 'Sucursal D — Santiago'),
(80015, 80003, 80002, '2024-08-10', 'Shipped',   3,  89.99,  269.97, 'Sucursal D — Santiago'),

-- Órdenes con múltiples líneas (misma orden, distintos productos)
(80016, 80001, 80001, '2024-09-05', 'Shipped',   2, 149.99,  299.98, 'Sucursal B — Bogotá'),
(80016, 80001, 80002, '2024-09-05', 'Shipped',   1,  89.99,   89.99, 'Sucursal B — Bogotá'),
(80017, 80004, 80003, '2024-10-01', 'Shipped',   4,  45.00,  180.00, 'Sucursal C — Lima'),
(80017, 80004, 80004, '2024-10-01', 'Shipped',   2,  74.50,  149.00, 'Sucursal C — Lima'),
(80018, 80006, 80001, '2024-11-12', 'Pending',   1, 149.99,  149.99, 'Sucursal D — Santiago');
