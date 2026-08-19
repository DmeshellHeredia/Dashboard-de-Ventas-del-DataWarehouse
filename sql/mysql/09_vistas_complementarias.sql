-- Script 09: Vistas analíticas complementarias
-- Base de datos: ventas_analitico
--
-- Amplían la cobertura de las preguntas de negocio sobre el modelo estrella.
-- Todas las vistas de ingreso reutilizan la vista base vw_detalle_ventas_validas
-- (definida en 04_crear_vistas.sql), que aplica el filtro Shipped/Delivered una
-- sola vez. Así, si la regla de "ingreso confirmado" cambia, basta con editar la
-- vista base y estas vistas se actualizan solas.
--
-- Prerrequisito: ejecutar antes 03_crear_tablas_analiticas.sql y 04_crear_vistas.sql.

USE ventas_analitico;

-- 1. Ventas por día 
-- Responde: "¿Cuántas ventas se realizaron en un día específico?"
CREATE OR REPLACE VIEW vw_ventas_por_dia AS
SELECT
    v.fecha_orden                       AS fecha,
    COUNT(DISTINCT v.orden_id)          AS total_ordenes,
    SUM(v.cantidad)                     AS unidades_vendidas,
    ROUND(SUM(v.total), 2)              AS ingresos_totales
FROM vw_detalle_ventas_validas v
GROUP BY v.fecha_orden
ORDER BY v.fecha_orden;

-- 2. Ventas por ciudad 
-- Responde: "¿Cuál es el volumen de ventas por ciudad?"
-- (el equivalente por país ya existe en vw_ventas_por_pais)
CREATE OR REPLACE VIEW vw_ventas_por_ciudad AS
SELECT
    c.pais,
    c.ciudad,
    COUNT(DISTINCT v.orden_id)          AS total_ordenes,
    SUM(v.cantidad)                     AS unidades_vendidas,
    ROUND(SUM(v.total), 2)              AS ingresos_totales
FROM vw_detalle_ventas_validas v
JOIN dim_clientes               c ON c.cliente_id = v.cliente_id
GROUP BY c.pais, c.ciudad
ORDER BY ingresos_totales DESC;

-- 3. Ventas por trimestre
-- Responde: "¿Cuál es la tendencia trimestral de ventas?"
-- La vista vw_ventas_por_trimestre se define en 04_crear_vistas.sql, donde
-- hace JOIN con dim_tiempo (coherente con el esquema estrella y con el resto
-- de vistas temporales). Se omite aquí para no duplicar la definición.

-- 4. Evolución de un producto en el tiempo (estacionalidad) 
-- Responde: "¿Cómo ha evolucionado la demanda de un producto?" y
--           "¿Existe estacionalidad en los productos más vendidos?"
-- Filtrar por producto_id o nombre_producto para ver la serie temporal de uno.
CREATE OR REPLACE VIEW vw_evolucion_producto_mes AS
SELECT
    p.producto_id,
    p.nombre_producto,
    p.categoria,
    DATE_FORMAT(v.fecha_orden, '%Y-%m')  AS periodo,
    YEAR(v.fecha_orden)                  AS anio,
    MONTH(v.fecha_orden)                 AS mes,
    SUM(v.cantidad)                      AS unidades_vendidas,
    ROUND(SUM(v.total), 2)               AS ingresos_totales
FROM vw_detalle_ventas_validas v
JOIN dim_productos             p ON p.producto_id = v.producto_id
GROUP BY p.producto_id, p.nombre_producto, p.categoria, periodo, anio, mes
ORDER BY p.producto_id, anio, mes;

-- 5. Precio promedio de venta por producto 
-- Responde: "¿Cuál es el precio promedio de venta por producto?"
-- NOTA: en este pipeline precio_unit se fija con el precio del catálogo, por lo
-- que precio_promedio_venta coincide con precio_catalogo (no hay descuentos por
-- línea). La columna queda lista para reflejar variaciones si en el futuro el
-- precio de venta difiere del de catálogo.
CREATE OR REPLACE VIEW vw_precio_promedio_producto AS
SELECT
    p.producto_id,
    p.nombre_producto,
    p.categoria,
    p.precio                            AS precio_catalogo,
    ROUND(AVG(d.precio_unit), 2)        AS precio_promedio_venta,
    SUM(d.cantidad)                     AS unidades_vendidas
FROM fact_detalle_ordenes d
JOIN fact_ordenes          o ON o.orden_id = d.orden_id
JOIN dim_productos         p ON p.producto_id = d.producto_id
WHERE o.estado IN ('Shipped', 'Delivered')
GROUP BY p.producto_id, p.nombre_producto, p.categoria, p.precio
ORDER BY unidades_vendidas DESC;

-- 6. Crecimiento porcentual mensual 
-- Responde: "Crecimiento porcentual de ventas por mes."
-- Usa la función de ventana LAG (MySQL 8.0+) sobre la vista mensual existente.
CREATE OR REPLACE VIEW vw_crecimiento_mensual AS
SELECT
    periodo,
    anio,
    mes,
    ingresos_totales,
    LAG(ingresos_totales) OVER (ORDER BY anio, mes)        AS ingresos_mes_anterior,
    ROUND(
        (ingresos_totales - LAG(ingresos_totales) OVER (ORDER BY anio, mes))
        / NULLIF(LAG(ingresos_totales) OVER (ORDER BY anio, mes), 0) * 100, 2
    )                                                       AS crecimiento_pct
FROM vw_ventas_por_mes;

-- 7. Participación de cada categoría en el total 
-- Responde: "¿Qué porcentaje de ventas representa cada categoría del total?"
CREATE OR REPLACE VIEW vw_categoria_participacion AS
SELECT
    p.categoria,
    COUNT(DISTINCT v.orden_id)          AS total_ordenes,
    ROUND(SUM(v.total), 2)              AS ingresos_totales,
    ROUND(SUM(v.total) * 100.0 /
        (SELECT SUM(total) FROM vw_detalle_ventas_validas), 2) AS porcentaje_del_total
FROM vw_detalle_ventas_validas v
JOIN dim_productos             p ON p.producto_id = v.producto_id
GROUP BY p.categoria
ORDER BY ingresos_totales DESC;

-- 8. Productos sin ventas (rotación cero) 
-- Responde: "¿Qué productos tienen menor rotación?" — incluye los que nunca se
-- vendieron, que las vistas con JOIN interno no muestran. Usa LEFT JOIN.
CREATE OR REPLACE VIEW vw_productos_sin_ventas AS
SELECT
    p.producto_id,
    p.nombre_producto,
    p.categoria,
    p.precio,
    p.existencias
FROM dim_productos              p
LEFT JOIN vw_detalle_ventas_validas v ON v.producto_id = p.producto_id
WHERE v.producto_id IS NULL
ORDER BY p.categoria, p.nombre_producto;

-- 9. Resumen por cliente (KPIs por cliente) 
-- Responde: "¿Cuántos productos compra un cliente por transacción?",
--           "Promedio de venta por cliente" y el ticket por cliente.
CREATE OR REPLACE VIEW vw_resumen_cliente AS
SELECT
    c.cliente_id,
    c.nombre_completo,
    c.ciudad,
    c.pais,
    COUNT(DISTINCT v.orden_id)                              AS total_ordenes,
    SUM(v.cantidad)                                        AS unidades_compradas,
    ROUND(SUM(v.total), 2)                                AS gasto_total,
    ROUND(SUM(v.total) / COUNT(DISTINCT v.orden_id), 2)   AS ticket_promedio,
    ROUND(SUM(v.cantidad) / COUNT(DISTINCT v.orden_id), 2) AS productos_por_transaccion
FROM vw_detalle_ventas_validas v
JOIN dim_clientes               c ON c.cliente_id = v.cliente_id
GROUP BY c.cliente_id, c.nombre_completo, c.ciudad, c.pais
ORDER BY gasto_total DESC;

-- 10. Participación del Top 5 de clientes en el total 
-- Responde: "¿Qué porcentaje del total de ventas pertenece al Top 5 de clientes?"
CREATE OR REPLACE VIEW vw_participacion_top5_clientes AS
SELECT
    ROUND(top5.ingresos_top5, 2)                           AS ingresos_top5,
    ROUND(tot.ingresos_totales, 2)                         AS ingresos_totales,
    ROUND(top5.ingresos_top5 * 100.0 / tot.ingresos_totales, 2) AS porcentaje_top5
FROM
    (SELECT SUM(gasto) AS ingresos_top5 FROM (
        SELECT c.cliente_id, SUM(v.total) AS gasto
        FROM vw_detalle_ventas_validas v
        JOIN dim_clientes c ON c.cliente_id = v.cliente_id
        GROUP BY c.cliente_id
        ORDER BY gasto DESC
        LIMIT 5
    ) t) top5
CROSS JOIN
    (SELECT SUM(total) AS ingresos_totales FROM vw_detalle_ventas_validas) tot;

SELECT 'Vistas complementarias creadas exitosamente.' AS Mensaje;
