-- Script 04: Vistas analíticas para reportes e indicadores
-- Base de datos: ventas_analitico
--
-- REGLA DE NEGOCIO — Estados válidos para ingresos:
--   ✔ Shipped   → entregado por el transportista, ingreso confirmado
--   ✔ Delivered → recibido por el cliente, ingreso confirmado
--   ✘ Pending   → aún no procesado, NO cuenta como ingreso
--   ✘ Cancelled → orden anulada, NO cuenta como ingreso
--
-- La vista base vw_detalle_ventas_validas aplica este filtro
-- una sola vez. El resto de las vistas la usan directamente.
-- vw_ordenes_por_estado es la única excepción: muestra TODOS
-- los estados para la gráfica de distribución del dashboard.

USE ventas_analitico;

-- VISTA BASE: líneas de detalle de ventas confirmadas
-- Solo incluye líneas cuya orden tiene estado Shipped o Delivered.
-- Expone los campos más usados de fact_ordenes para evitar
-- que las vistas derivadas tengan que re-hacer el JOIN.
CREATE OR REPLACE VIEW vw_detalle_ventas_validas AS
SELECT
    d.orden_id,
    d.producto_id,
    d.cantidad,
    d.total,
    o.cliente_id,
    o.fecha_id,
    o.fecha_orden,
    o.estado
FROM fact_detalle_ordenes d
JOIN fact_ordenes          o ON o.orden_id = d.orden_id
WHERE o.estado IN ('Shipped', 'Delivered');

-- Ventas totales por categoría de producto
CREATE OR REPLACE VIEW vw_ventas_por_categoria AS
SELECT
    p.categoria,
    COUNT(DISTINCT v.orden_id)          AS total_ordenes,
    SUM(v.cantidad)                     AS unidades_vendidas,
    ROUND(SUM(v.total), 2)              AS ingresos_totales,
    ROUND(AVG(v.total), 2)              AS ticket_promedio
FROM vw_detalle_ventas_validas v
JOIN dim_productos             p ON p.producto_id = v.producto_id
GROUP BY p.categoria
ORDER BY ingresos_totales DESC;

-- Ventas por mes y año (evolución temporal)
-- Ahora obtiene el periodo desde dim_tiempo (JOIN por fecha_id) en lugar
-- de calcularlo con funciones de fecha: demuestra el uso de la dimensión
-- tiempo del esquema estrella. Conserva las columnas que consume el dashboard.
CREATE OR REPLACE VIEW vw_ventas_por_mes AS
SELECT
    t.anio,
    t.mes,
    t.nombre_mes,
    CONCAT(t.anio, '-', LPAD(t.mes, 2, '0')) AS periodo,
    COUNT(DISTINCT v.orden_id)               AS total_ordenes,
    SUM(v.cantidad)                          AS unidades_vendidas,
    ROUND(SUM(v.total), 2)                   AS ingresos_totales
FROM vw_detalle_ventas_validas v
JOIN dim_tiempo                t ON t.fecha_id = v.fecha_id
GROUP BY t.anio, t.mes, t.nombre_mes
ORDER BY t.anio, t.mes;

-- Ventas por trimestre (evolución temporal agregada, usa dim_tiempo)
-- Responde: tendencia trimestral y crecimiento por trimestre.
CREATE OR REPLACE VIEW vw_ventas_por_trimestre AS
SELECT
    t.anio,
    t.trimestre,
    CONCAT(t.anio, '-T', t.trimestre)   AS periodo,
    COUNT(DISTINCT v.orden_id)          AS total_ordenes,
    SUM(v.cantidad)                     AS unidades_vendidas,
    ROUND(SUM(v.total), 2)              AS ingresos_totales
FROM vw_detalle_ventas_validas v
JOIN dim_tiempo                t ON t.fecha_id = v.fecha_id
GROUP BY t.anio, t.trimestre
ORDER BY t.anio, t.trimestre;

-- Top 10 productos con mayores ingresos (ingresos confirmados)
-- NOTA: mide ingresos (precio × cantidad), no rentabilidad (no hay datos de costo).
CREATE OR REPLACE VIEW vw_top_productos AS
SELECT
    p.producto_id,
    p.nombre_producto,
    p.categoria,
    SUM(v.cantidad)                     AS unidades_vendidas,
    ROUND(SUM(v.total), 2)              AS ingresos_totales
FROM vw_detalle_ventas_validas v
JOIN dim_productos             p ON p.producto_id = v.producto_id
GROUP BY p.producto_id, p.nombre_producto, p.categoria
ORDER BY ingresos_totales DESC
LIMIT 10;

-- Top 20 clientes con mayor gasto confirmado
CREATE OR REPLACE VIEW vw_top_clientes AS
SELECT
    c.cliente_id,
    c.nombre_completo,
    c.ciudad,
    c.pais,
    COUNT(DISTINCT v.orden_id)          AS total_ordenes,
    ROUND(SUM(v.total), 2)              AS gasto_total
FROM vw_detalle_ventas_validas v
JOIN dim_clientes               c ON c.cliente_id = v.cliente_id
GROUP BY c.cliente_id, c.nombre_completo, c.ciudad, c.pais
ORDER BY gasto_total DESC
LIMIT 20;

-- Resumen general del negocio (KPIs del dashboard)
CREATE OR REPLACE VIEW vw_resumen_general AS
SELECT
    COUNT(DISTINCT v.orden_id)          AS total_ordenes,
    COUNT(DISTINCT v.cliente_id)        AS clientes_activos,
    COUNT(DISTINCT v.producto_id)       AS productos_vendidos,
    SUM(v.cantidad)                     AS unidades_totales,
    ROUND(SUM(v.total), 2)              AS ingresos_totales,
    ROUND(AVG(v.total), 2)              AS valor_promedio_linea,
    MIN(v.fecha_orden)                  AS primer_venta,
    MAX(v.fecha_orden)                  AS ultima_venta
FROM vw_detalle_ventas_validas v;

-- Distribución por estado de órdenes
-- EXCEPCIÓN: incluye TODOS los estados (sin filtro).
-- Sirve para la gráfica de dona del dashboard que muestra
-- la proporción de Shipped/Pending/Cancelled/Delivered.
CREATE OR REPLACE VIEW vw_ordenes_por_estado AS
SELECT
    estado,
    COUNT(*)                            AS cantidad_ordenes,
    ROUND(COUNT(*) * 100.0 /
        (SELECT COUNT(*) FROM fact_ordenes), 2) AS porcentaje
FROM fact_ordenes
GROUP BY estado
ORDER BY cantidad_ordenes DESC;

-- Ingresos por país del cliente
CREATE OR REPLACE VIEW vw_ventas_por_pais AS
SELECT
    c.pais,
    COUNT(DISTINCT v.orden_id)          AS total_ordenes,
    ROUND(SUM(v.total), 2)              AS ingresos_totales
FROM vw_detalle_ventas_validas v
JOIN dim_clientes               c ON c.cliente_id = v.cliente_id
GROUP BY c.pais
ORDER BY ingresos_totales DESC;

-- Historial de ejecuciones ETL (vista cross-database)
-- Lee desde ventas_staging.ctrl_ejecuciones_etl.
-- Con SQL SECURITY DEFINER, dashboard_usuario puede consultarla
-- sin necesitar permisos directos sobre ventas_staging.
-- El DEFINER (quien ejecute este script) necesita acceso a ambas bases.
CREATE OR REPLACE VIEW vw_ejecuciones_etl AS
SELECT
    id                                                               AS ejecucion_id,
    nombre_proceso,
    fecha_inicio,
    fecha_fin,
    TIMESTAMPDIFF(SECOND, fecha_inicio, COALESCE(fecha_fin, NOW())) AS duracion_segundos,
    registros_leidos,
    registros_validos,
    registros_rechazados,
    estado,
    mensaje
FROM ventas_staging.ctrl_ejecuciones_etl;

SELECT 'Vistas analíticas creadas exitosamente.' AS Mensaje;
