-- Script 05: Consultas de indicadores de ventas (KPIs)
-- Base de datos: ventas_analitico
--
-- REGLA: Solo Shipped y Delivered cuentan como ingreso real.
-- Todas las consultas que suman ingresos usan la vista base
-- vw_detalle_ventas_validas o las vistas derivadas de ella.

USE ventas_analitico;

-- KPI 1: Ingresos totales, unidades y ticket promedio por orden
-- Usa vw_detalle_ventas_validas para excluir Pending/Cancelled
SELECT
    COUNT(DISTINCT orden_id)                              AS total_ordenes,
    SUM(cantidad)                                         AS unidades_totales,
    ROUND(SUM(total), 2)                                  AS ingresos_totales,
    ROUND(SUM(total) / NULLIF(COUNT(DISTINCT orden_id), 0), 2) AS ticket_promedio_por_orden
FROM vw_detalle_ventas_validas;

-- KPI 2: Ventas por categoría (resumen ejecutivo)
SELECT * FROM vw_ventas_por_categoria;

-- KPI 3: Evolución mensual de ingresos (JOIN con dim_tiempo)
SELECT * FROM vw_ventas_por_mes;

-- KPI 3b: Evolución trimestral de ingresos (dimensión tiempo)
-- Responde: tendencia trimestral y estacionalidad por trimestre.
SELECT * FROM vw_ventas_por_trimestre;

-- KPI 4: Top 10 productos con mayores ingresos (mide ingresos, no rentabilidad)
SELECT * FROM vw_top_productos;

-- KPI 5: Top 20 mejores clientes
SELECT * FROM vw_top_clientes;

-- KPI 6: Distribución de estados de órdenes
-- NOTA: Esta consulta SÍ incluye Pending y Cancelled.
-- Su propósito es mostrar la distribución de todos los
-- estados, no calcular ingresos.
SELECT * FROM vw_ordenes_por_estado;

-- KPI 7: Ingresos por país del cliente
SELECT * FROM vw_ventas_por_pais LIMIT 20;

-- KPI 8: Crecimiento mes a mes (variación porcentual)
-- Basado en vw_ventas_por_mes que ya filtra estados válidos
SELECT
    periodo,
    ingresos_totales,
    LAG(ingresos_totales) OVER (ORDER BY periodo)   AS mes_anterior,
    ROUND(
        (ingresos_totales - LAG(ingresos_totales) OVER (ORDER BY periodo))
        / NULLIF(LAG(ingresos_totales) OVER (ORDER BY periodo), 0) * 100,
    2)                                               AS variacion_pct
FROM vw_ventas_por_mes;

-- KPI 9: Resumen general del negocio (dashboard cards)
SELECT * FROM vw_resumen_general;

-- KPI 10: Producto más vendido (en unidades) por categoría
-- Ordena por unidades vendidas para responder literalmente "el más vendido".
-- (KPI 4 ya cubre el ranking por ingresos; este mide volumen físico.)
-- Usa vw_detalle_ventas_validas para excluir Pending/Cancelled
SELECT categoria, nombre_producto, unidades_vendidas, ingresos_totales
FROM (
    SELECT
        p.categoria,
        p.nombre_producto,
        SUM(v.cantidad)                             AS unidades_vendidas,
        ROUND(SUM(v.total), 2)                      AS ingresos_totales,
        ROW_NUMBER() OVER (
            PARTITION BY p.categoria
            ORDER BY SUM(v.cantidad) DESC
        )                                           AS rn
    FROM vw_detalle_ventas_validas v
    JOIN dim_productos             p ON p.producto_id = v.producto_id
    GROUP BY p.categoria, p.nombre_producto
) ranked
WHERE rn = 1
ORDER BY unidades_vendidas DESC;

-- KPI 11: Órdenes con ingreso frente al total de órdenes
-- Compara CANTIDAD de órdenes (no importes): cuántas de todas las órdenes
-- llegaron a generar ingreso real (Shipped/Delivered) vs. el total.
SELECT
    (SELECT COUNT(*) FROM fact_ordenes)                          AS ordenes_totales,
    (SELECT COUNT(DISTINCT orden_id)
     FROM vw_detalle_ventas_validas)                             AS ordenes_con_ingreso,
    (SELECT COUNT(*) FROM fact_ordenes
     WHERE estado IN ('Pending'))                                AS ordenes_pendientes,
    (SELECT COUNT(*) FROM fact_ordenes
     WHERE estado IN ('Cancelled', 'Cancelada'))                 AS ordenes_canceladas,
    ROUND(
        (SELECT COUNT(DISTINCT orden_id) FROM vw_detalle_ventas_validas)
        * 100.0 / NULLIF((SELECT COUNT(*) FROM fact_ordenes), 0),
    2)                                                           AS pct_ordenes_con_ingreso;
