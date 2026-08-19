-- Script 12: Consultas de validación de la base TRANSACCIONAL (ventas_oltp)
--
-- Estas consultas demuestran que la carga (SembradorOltp) pobló correctamente
-- el modelo y que se respeta la integridad referencial entre las tablas.
-- Ejecutar DESPUÉS de cargar los datos con el sembrador.
--
-- Las consultas de integridad (2 a 6) deben devolver 0. Un valor > 0 indicaría
-- una violación de la relación entre tablas.

USE ventas_oltp;

-- 1. Conteo de registros cargados por tabla -----------------------------------
--    Demuestra que todas las entidades y catálogos quedaron poblados.
SELECT 'paises'          AS tabla, COUNT(*) AS registros FROM paises
UNION ALL SELECT 'ciudades',        COUNT(*) FROM ciudades
UNION ALL SELECT 'categorias',      COUNT(*) FROM categorias
UNION ALL SELECT 'estados_orden',   COUNT(*) FROM estados_orden
UNION ALL SELECT 'fuentes_datos',   COUNT(*) FROM fuentes_datos
UNION ALL SELECT 'clientes',        COUNT(*) FROM clientes
UNION ALL SELECT 'productos',       COUNT(*) FROM productos
UNION ALL SELECT 'ordenes',         COUNT(*) FROM ordenes
UNION ALL SELECT 'detalle_ordenes', COUNT(*) FROM detalle_ordenes;

-- 2. Líneas de detalle huérfanas (sin orden o sin producto) -> debe ser 0 -----
--    Verifica la integridad referencial de detalle_ordenes.
SELECT COUNT(*) AS detalles_huerfanos
FROM detalle_ordenes d
LEFT JOIN ordenes   o ON o.orden_id    = d.orden_id
LEFT JOIN productos p ON p.producto_id = d.producto_id
WHERE o.orden_id IS NULL OR p.producto_id IS NULL;

-- 3. Órdenes con cliente o estado inexistente -> debe ser 0 -------------------
--    Verifica la integridad referencial de ordenes.
SELECT COUNT(*) AS ordenes_invalidas
FROM ordenes o
LEFT JOIN clientes      c ON c.cliente_id = o.cliente_id
LEFT JOIN estados_orden e ON e.estado_id  = o.estado_id
WHERE c.cliente_id IS NULL OR e.estado_id IS NULL;

-- 4. Clientes con ciudad inexistente (FK rota) -> debe ser 0 ------------------
--    Se excluyen los clientes sin ciudad (ciudad_id NULL es válido).
SELECT COUNT(*) AS clientes_ciudad_rota
FROM clientes c
WHERE c.ciudad_id IS NOT NULL
  AND NOT EXISTS (SELECT 1 FROM ciudades ci WHERE ci.ciudad_id = c.ciudad_id);

-- 5. Productos con categoría inexistente -> debe ser 0 -----------------------
--    categoria_id es NOT NULL, así que toda fila debe apuntar a una categoría.
SELECT COUNT(*) AS productos_categoria_rota
FROM productos p
WHERE NOT EXISTS (SELECT 1 FROM categorias cat WHERE cat.categoria_id = p.categoria_id);

-- 6. Consistencia del total calculado (total = cantidad * precio_unit) -> 0 ---
--    La columna total es GENERATED; esta consulta confirma que la regla se cumple.
SELECT COUNT(*) AS totales_incorrectos
FROM detalle_ordenes
WHERE total <> ROUND(cantidad * precio_unit, 2);

-- 7. Prueba de integridad "en positivo": Top 10 clientes por gasto -----------
--    Recorre clientes -> ordenes -> detalle_ordenes -> productos con JOINs;
--    que devuelva filas coherentes demuestra que las relaciones funcionan.
SELECT
    c.cliente_id,
    CONCAT(c.nombre, ' ', c.apellido)   AS cliente,
    ci.nombre                           AS ciudad,
    COUNT(DISTINCT o.orden_id)          AS total_ordenes,
    ROUND(SUM(d.total), 2)              AS total_gastado
FROM clientes           c
JOIN ordenes            o  ON o.cliente_id  = c.cliente_id
JOIN detalle_ordenes    d  ON d.orden_id    = o.orden_id
LEFT JOIN ciudades      ci ON ci.ciudad_id  = c.ciudad_id
GROUP BY c.cliente_id, cliente, ci.nombre
ORDER BY total_gastado DESC
LIMIT 10;
