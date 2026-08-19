-- Script 11: Vistas de la base TRANSACCIONAL (ventas_oltp)
--
-- El modelo OLTP está normalizado (3FN): los textos como país, ciudad,
-- categoría o estado viven en tablas de catálogo referenciadas por FK. Estas
-- vistas vuelven a unir (JOIN) esas tablas para presentar la información de
-- forma legible, sin desnormalizar el almacenamiento.
--
-- Prerrequisito: 08_crear_base_transaccional_oltp.sql y datos cargados con el
-- sembrador (SembradorOltp). Ejecutar como root o etl_usuario.

USE ventas_oltp;

-- ----------------------------------------------------------------------------
-- vw_ordenes_detalladas
-- Una fila por línea de detalle, con todo su contexto resuelto: cliente,
-- ubicación, estado, producto y categoría. Es la vista "todo en uno" del OLTP.
-- ----------------------------------------------------------------------------
CREATE OR REPLACE VIEW vw_ordenes_detalladas AS
SELECT
    o.orden_id,
    o.fecha_orden,
    eo.nombre                        AS estado,
    c.cliente_id,
    CONCAT(c.nombre, ' ', c.apellido) AS cliente,
    ci.nombre                        AS ciudad,
    pa.nombre                        AS pais,
    p.producto_id,
    p.nombre_producto,
    cat.nombre                       AS categoria,
    d.cantidad,
    d.precio_unit,
    d.total
FROM detalle_ordenes d
JOIN ordenes        o   ON o.orden_id     = d.orden_id
JOIN estados_orden  eo  ON eo.estado_id   = o.estado_id
JOIN clientes       c   ON c.cliente_id   = o.cliente_id
LEFT JOIN ciudades  ci  ON ci.ciudad_id   = c.ciudad_id
LEFT JOIN paises    pa  ON pa.pais_id     = ci.pais_id
JOIN productos      p   ON p.producto_id  = d.producto_id
JOIN categorias     cat ON cat.categoria_id = p.categoria_id;

-- ----------------------------------------------------------------------------
-- vw_resumen_ordenes
-- Una fila por orden con su total calculado (suma de las líneas de detalle).
-- ----------------------------------------------------------------------------
CREATE OR REPLACE VIEW vw_resumen_ordenes AS
SELECT
    o.orden_id,
    o.fecha_orden,
    eo.nombre                          AS estado,
    CONCAT(c.nombre, ' ', c.apellido)  AS cliente,
    COUNT(d.detalle_id)                AS lineas,
    COALESCE(SUM(d.cantidad), 0)       AS unidades,
    ROUND(COALESCE(SUM(d.total), 0), 2) AS total_orden
FROM ordenes            o
JOIN estados_orden      eo ON eo.estado_id = o.estado_id
JOIN clientes           c  ON c.cliente_id = o.cliente_id
LEFT JOIN detalle_ordenes d ON d.orden_id  = o.orden_id
GROUP BY o.orden_id, o.fecha_orden, eo.nombre, cliente;

-- ----------------------------------------------------------------------------
-- vw_clientes_ubicacion
-- Clientes con su ciudad, país y fuente resueltos por FK.
-- ----------------------------------------------------------------------------
CREATE OR REPLACE VIEW vw_clientes_ubicacion AS
SELECT
    c.cliente_id,
    c.nombre,
    c.apellido,
    c.correo,
    c.telefono,
    ci.nombre AS ciudad,
    pa.nombre AS pais,
    f.nombre  AS fuente
FROM clientes           c
LEFT JOIN ciudades      ci ON ci.ciudad_id = c.ciudad_id
LEFT JOIN paises        pa ON pa.pais_id   = ci.pais_id
LEFT JOIN fuentes_datos f  ON f.fuente_id  = c.fuente_id;

-- ----------------------------------------------------------------------------
-- vw_catalogo_productos
-- Productos con su categoría y fuente resueltas por FK.
-- ----------------------------------------------------------------------------
CREATE OR REPLACE VIEW vw_catalogo_productos AS
SELECT
    p.producto_id,
    p.nombre_producto,
    cat.nombre AS categoria,
    p.precio,
    p.existencias,
    f.nombre   AS fuente
FROM productos          p
JOIN categorias         cat ON cat.categoria_id = p.categoria_id
LEFT JOIN fuentes_datos f   ON f.fuente_id       = p.fuente_id;

-- ----------------------------------------------------------------------------
-- vw_ventas_por_pais
-- Ingresos y número de órdenes agrupados por país del cliente.
-- ----------------------------------------------------------------------------
CREATE OR REPLACE VIEW vw_ventas_por_pais AS
SELECT
    pa.nombre                          AS pais,
    COUNT(DISTINCT o.orden_id)         AS total_ordenes,
    ROUND(COALESCE(SUM(d.total), 0), 2) AS ingresos_totales
FROM detalle_ordenes d
JOIN ordenes        o  ON o.orden_id   = d.orden_id
JOIN clientes       c  ON c.cliente_id = o.cliente_id
LEFT JOIN ciudades  ci ON ci.ciudad_id = c.ciudad_id
LEFT JOIN paises    pa ON pa.pais_id   = ci.pais_id
GROUP BY pa.nombre
ORDER BY ingresos_totales DESC;

-- ----------------------------------------------------------------------------
-- vw_productos_stock_bajo
-- Productos con existencias por debajo de un umbral (alerta de reposición).
-- ----------------------------------------------------------------------------
CREATE OR REPLACE VIEW vw_productos_stock_bajo AS
SELECT
    p.producto_id,
    p.nombre_producto,
    cat.nombre AS categoria,
    p.existencias
FROM productos      p
JOIN categorias     cat ON cat.categoria_id = p.categoria_id
WHERE p.existencias < 10
ORDER BY p.existencias ASC;

SELECT 'Vistas de la base transaccional OLTP creadas exitosamente.' AS Mensaje;
