-- Script 07: Bases de datos para prueba de rendimiento
-- Ejecutar como root UNA SOLA VEZ antes de usar Modo = "Completa"
--
-- Crea dos bases de datos separadas para la prueba end-to-end:
--   ventas_staging_perf   → recibe datos sintéticos de staging
--   ventas_analitico_perf → recibe datos transformados analíticos
--
-- Estas bases son independientes de ventas_staging y ventas_analitico.
-- Los datos reales NUNCA se ven afectados por la prueba de rendimiento.
--
-- Después de ejecutar este script, completar en appsettings.json:
--   CadenaConexionStagingPerf:   ...Database=ventas_staging_perf;...
--   CadenaConexionAnaliticoPerf: ...Database=ventas_analitico_perf;...

-- Crear bases de datos
CREATE DATABASE IF NOT EXISTS ventas_staging_perf
    DEFAULT CHARACTER SET utf8mb4
    DEFAULT COLLATE utf8mb4_unicode_ci;

CREATE DATABASE IF NOT EXISTS ventas_analitico_perf
    DEFAULT CHARACTER SET utf8mb4
    DEFAULT COLLATE utf8mb4_unicode_ci;

-- ALL PRIVILEGES es necesario porque PruebaRendimientoCompleta crea las tablas
-- (CREATE TABLE IF NOT EXISTS) y define FK (REFERENCES) en cada ejecución.
-- Estas bases solo contienen datos sintéticos de prueba, nunca datos reales.
GRANT ALL PRIVILEGES ON ventas_staging_perf.*   TO 'etl_usuario'@'localhost';
GRANT ALL PRIVILEGES ON ventas_analitico_perf.* TO 'etl_usuario'@'localhost';

FLUSH PRIVILEGES;

-- Las tablas dentro de cada base se crean automáticamente al iniciar
-- la prueba (PruebaRendimientoCompleta.PrepararTablasAsync usa
-- CREATE TABLE IF NOT EXISTS en cada ejecución).

SELECT 'Bases de datos de rendimiento creadas y permisos asignados.' AS Mensaje;
SELECT 'Próximo paso: completar CadenaConexionStagingPerf y CadenaConexionAnaliticoPerf' AS Mensaje;
SELECT 'en appsettings.json y establecer PruebasRendimiento.Modo = "Completa".' AS Mensaje;
