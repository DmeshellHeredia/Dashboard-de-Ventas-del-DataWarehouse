-- Script 10: Procedimientos almacenados de la base TRANSACCIONAL (ventas_oltp)
--
-- Encapsulan las operaciones de carga e inserción respetando la integridad
-- referencial: resuelven/crean los catálogos (país, ciudad, categoría, fuente)
-- y luego insertan la entidad principal, todo dentro de una transacción con
-- manejo de errores por excepción (HANDLER + ROLLBACK + RESIGNAL).
--
-- Prerrequisito: haber ejecutado 08_crear_base_transaccional_oltp.sql.
-- Ejecutar como root en MySQL Workbench.

USE ventas_oltp;

DELIMITER $$

-- ----------------------------------------------------------------------------
-- sp_registrar_cliente
-- Inserta un cliente resolviendo (o creando) su país, ciudad y fuente.
-- Valida campos obligatorios. Devuelve el nuevo cliente_id.
-- ----------------------------------------------------------------------------
DROP PROCEDURE IF EXISTS sp_registrar_cliente $$
CREATE PROCEDURE sp_registrar_cliente(
    IN  p_nombre     VARCHAR(100),
    IN  p_apellido   VARCHAR(100),
    IN  p_correo     VARCHAR(200),
    IN  p_telefono   VARCHAR(50),
    IN  p_ciudad     VARCHAR(100),
    IN  p_pais       VARCHAR(100),
    IN  p_fuente     VARCHAR(100),
    OUT p_cliente_id INT
)
BEGIN
    DECLARE v_pais_id   INT DEFAULT NULL;
    DECLARE v_ciudad_id INT DEFAULT NULL;
    DECLARE v_fuente_id INT DEFAULT NULL;

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    -- Validación de campos obligatorios
    IF p_nombre IS NULL OR TRIM(p_nombre) = ''
       OR p_apellido IS NULL OR TRIM(p_apellido) = '' THEN
        SIGNAL SQLSTATE '45000'
            SET MESSAGE_TEXT = 'nombre y apellido son obligatorios';
    END IF;

    START TRANSACTION;

    -- Resolver o crear país
    IF p_pais IS NOT NULL AND TRIM(p_pais) <> '' THEN
        SELECT pais_id INTO v_pais_id FROM paises WHERE nombre = p_pais LIMIT 1;
        IF v_pais_id IS NULL THEN
            INSERT INTO paises (nombre) VALUES (p_pais);
            SET v_pais_id = LAST_INSERT_ID();
        END IF;

        -- Resolver o crear ciudad (dentro de ese país)
        IF p_ciudad IS NOT NULL AND TRIM(p_ciudad) <> '' THEN
            SELECT ciudad_id INTO v_ciudad_id FROM ciudades
             WHERE nombre = p_ciudad AND pais_id = v_pais_id LIMIT 1;
            IF v_ciudad_id IS NULL THEN
                INSERT INTO ciudades (nombre, pais_id) VALUES (p_ciudad, v_pais_id);
                SET v_ciudad_id = LAST_INSERT_ID();
            END IF;
        END IF;
    END IF;

    -- Resolver o crear fuente
    IF p_fuente IS NOT NULL AND TRIM(p_fuente) <> '' THEN
        SELECT fuente_id INTO v_fuente_id FROM fuentes_datos WHERE nombre = p_fuente LIMIT 1;
        IF v_fuente_id IS NULL THEN
            INSERT INTO fuentes_datos (nombre, tipo) VALUES (p_fuente, 'MANUAL');
            SET v_fuente_id = LAST_INSERT_ID();
        END IF;
    END IF;

    INSERT INTO clientes (nombre, apellido, correo, telefono, ciudad_id, fuente_id)
    VALUES (p_nombre, p_apellido, p_correo, p_telefono, v_ciudad_id, v_fuente_id);

    SET p_cliente_id = LAST_INSERT_ID();
    COMMIT;
END $$

-- ----------------------------------------------------------------------------
-- sp_registrar_producto
-- Inserta un producto resolviendo (o creando) su categoría y fuente.
-- Valida nombre, precio y existencias. Devuelve el nuevo producto_id.
-- ----------------------------------------------------------------------------
DROP PROCEDURE IF EXISTS sp_registrar_producto $$
CREATE PROCEDURE sp_registrar_producto(
    IN  p_nombre      VARCHAR(200),
    IN  p_categoria   VARCHAR(100),
    IN  p_precio      DECIMAL(12,2),
    IN  p_existencias INT,
    IN  p_fuente      VARCHAR(100),
    OUT p_producto_id INT
)
BEGIN
    DECLARE v_categoria_id INT DEFAULT NULL;
    DECLARE v_fuente_id    INT DEFAULT NULL;

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    IF p_nombre IS NULL OR TRIM(p_nombre) = '' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'nombre_producto es obligatorio';
    END IF;
    IF p_categoria IS NULL OR TRIM(p_categoria) = '' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'categoria es obligatoria';
    END IF;
    IF p_precio IS NULL OR p_precio < 0 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'precio debe ser >= 0';
    END IF;
    IF p_existencias IS NULL OR p_existencias < 0 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'existencias debe ser >= 0';
    END IF;

    START TRANSACTION;

    SELECT categoria_id INTO v_categoria_id FROM categorias WHERE nombre = p_categoria LIMIT 1;
    IF v_categoria_id IS NULL THEN
        INSERT INTO categorias (nombre) VALUES (p_categoria);
        SET v_categoria_id = LAST_INSERT_ID();
    END IF;

    IF p_fuente IS NOT NULL AND TRIM(p_fuente) <> '' THEN
        SELECT fuente_id INTO v_fuente_id FROM fuentes_datos WHERE nombre = p_fuente LIMIT 1;
        IF v_fuente_id IS NULL THEN
            INSERT INTO fuentes_datos (nombre, tipo) VALUES (p_fuente, 'MANUAL');
            SET v_fuente_id = LAST_INSERT_ID();
        END IF;
    END IF;

    INSERT INTO productos (nombre_producto, categoria_id, precio, existencias, fuente_id)
    VALUES (p_nombre, v_categoria_id, p_precio, p_existencias, v_fuente_id);

    SET p_producto_id = LAST_INSERT_ID();
    COMMIT;
END $$

-- ----------------------------------------------------------------------------
-- sp_registrar_orden
-- Inserta la cabecera de una orden. Valida que el cliente exista (integridad
-- referencial) y resuelve/crea el estado y la fuente. Devuelve el orden_id.
-- ----------------------------------------------------------------------------
DROP PROCEDURE IF EXISTS sp_registrar_orden $$
CREATE PROCEDURE sp_registrar_orden(
    IN  p_cliente_id  INT,
    IN  p_fecha_orden DATE,
    IN  p_estado      VARCHAR(50),
    IN  p_fuente      VARCHAR(100),
    OUT p_orden_id    INT
)
BEGIN
    DECLARE v_estado_id INT DEFAULT NULL;
    DECLARE v_fuente_id INT DEFAULT NULL;
    DECLARE v_existe    INT DEFAULT 0;

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    -- Integridad referencial: el cliente debe existir
    SELECT COUNT(*) INTO v_existe FROM clientes WHERE cliente_id = p_cliente_id;
    IF v_existe = 0 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'el cliente_id no existe';
    END IF;
    IF p_fecha_orden IS NULL THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'fecha_orden es obligatoria';
    END IF;
    IF p_estado IS NULL OR TRIM(p_estado) = '' THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'estado es obligatorio';
    END IF;

    START TRANSACTION;

    SELECT estado_id INTO v_estado_id FROM estados_orden WHERE nombre = p_estado LIMIT 1;
    IF v_estado_id IS NULL THEN
        INSERT INTO estados_orden (nombre) VALUES (p_estado);
        SET v_estado_id = LAST_INSERT_ID();
    END IF;

    IF p_fuente IS NOT NULL AND TRIM(p_fuente) <> '' THEN
        SELECT fuente_id INTO v_fuente_id FROM fuentes_datos WHERE nombre = p_fuente LIMIT 1;
        IF v_fuente_id IS NULL THEN
            INSERT INTO fuentes_datos (nombre, tipo) VALUES (p_fuente, 'MANUAL');
            SET v_fuente_id = LAST_INSERT_ID();
        END IF;
    END IF;

    INSERT INTO ordenes (cliente_id, fecha_orden, estado_id, fuente_id)
    VALUES (p_cliente_id, p_fecha_orden, v_estado_id, v_fuente_id);

    SET p_orden_id = LAST_INSERT_ID();
    COMMIT;
END $$

-- ----------------------------------------------------------------------------
-- sp_agregar_detalle_orden
-- Inserta una línea de detalle. Valida cantidad > 0, que la orden y el
-- producto existan, y toma el precio_unit del catálogo (snapshot). El total
-- lo calcula la columna generada. Devuelve el detalle_id.
-- ----------------------------------------------------------------------------
DROP PROCEDURE IF EXISTS sp_agregar_detalle_orden $$
CREATE PROCEDURE sp_agregar_detalle_orden(
    IN  p_orden_id    INT,
    IN  p_producto_id INT,
    IN  p_cantidad    INT,
    OUT p_detalle_id  INT
)
BEGIN
    DECLARE v_precio DECIMAL(12,2) DEFAULT NULL;
    DECLARE v_existe INT DEFAULT 0;

    DECLARE EXIT HANDLER FOR SQLEXCEPTION
    BEGIN
        ROLLBACK;
        RESIGNAL;
    END;

    IF p_cantidad IS NULL OR p_cantidad <= 0 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'cantidad debe ser > 0';
    END IF;

    -- Integridad referencial: la orden debe existir
    SELECT COUNT(*) INTO v_existe FROM ordenes WHERE orden_id = p_orden_id;
    IF v_existe = 0 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'el orden_id no existe';
    END IF;

    -- Integridad referencial: el producto debe existir; se toma su precio
    SELECT precio INTO v_precio FROM productos WHERE producto_id = p_producto_id LIMIT 1;
    IF v_precio IS NULL THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'el producto_id no existe';
    END IF;

    START TRANSACTION;

    INSERT INTO detalle_ordenes (orden_id, producto_id, cantidad, precio_unit)
    VALUES (p_orden_id, p_producto_id, p_cantidad, v_precio);

    SET p_detalle_id = LAST_INSERT_ID();
    COMMIT;
END $$

-- ----------------------------------------------------------------------------
-- sp_resumen_ventas
-- Devuelve un resumen global del contenido cargado en el OLTP.
-- ----------------------------------------------------------------------------
DROP PROCEDURE IF EXISTS sp_resumen_ventas $$
CREATE PROCEDURE sp_resumen_ventas()
BEGIN
    SELECT
        (SELECT COUNT(*) FROM clientes)                    AS total_clientes,
        (SELECT COUNT(*) FROM productos)                   AS total_productos,
        (SELECT COUNT(*) FROM ordenes)                     AS total_ordenes,
        (SELECT COUNT(*) FROM detalle_ordenes)             AS total_lineas,
        (SELECT COALESCE(SUM(cantidad), 0) FROM detalle_ordenes) AS unidades_vendidas,
        (SELECT ROUND(COALESCE(SUM(total), 0), 2) FROM detalle_ordenes) AS ingresos_totales;
END $$

-- ----------------------------------------------------------------------------
-- sp_ventas_por_cliente
-- Devuelve las órdenes y el gasto total de un cliente (valida que exista).
-- ----------------------------------------------------------------------------
DROP PROCEDURE IF EXISTS sp_ventas_por_cliente $$
CREATE PROCEDURE sp_ventas_por_cliente(
    IN p_cliente_id INT
)
BEGIN
    DECLARE v_existe INT DEFAULT 0;

    SELECT COUNT(*) INTO v_existe FROM clientes WHERE cliente_id = p_cliente_id;
    IF v_existe = 0 THEN
        SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'el cliente_id no existe';
    END IF;

    SELECT
        o.orden_id,
        o.fecha_orden,
        eo.nombre                         AS estado,
        COUNT(d.detalle_id)               AS lineas,
        ROUND(COALESCE(SUM(d.total), 0), 2) AS total_orden
    FROM ordenes            o
    JOIN estados_orden      eo ON eo.estado_id = o.estado_id
    LEFT JOIN detalle_ordenes d ON d.orden_id  = o.orden_id
    WHERE o.cliente_id = p_cliente_id
    GROUP BY o.orden_id, o.fecha_orden, eo.nombre
    ORDER BY o.fecha_orden;
END $$

DELIMITER ;

-- Permitir al usuario del ETL ejecutar los procedimientos
GRANT EXECUTE ON ventas_oltp.* TO 'etl_usuario'@'localhost';
FLUSH PRIVILEGES;

SELECT 'Procedimientos almacenados del OLTP creados exitosamente.' AS Mensaje;
