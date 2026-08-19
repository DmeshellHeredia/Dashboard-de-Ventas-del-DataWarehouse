-- Script 01: Crear esquemas de base de datos y usuarios
--
-- ANTES DE EJECUTAR:
-- Reemplazar los tres placeholders con contraseñas reales:
--
--   CAMBIAR_PASSWORD_ETL       → contraseña para etl_usuario
--   CAMBIAR_PASSWORD_DASHBOARD → contraseña para dashboard_usuario
--
-- Copiar exactamente las mismas contraseñas en los archivos:
--   src/EtlServicio/appsettings.json        (de appsettings.example.json)
--   dashboard/appsettings.json              (de appsettings.example.json)

CREATE DATABASE IF NOT EXISTS ventas_staging
    CHARACTER SET utf8mb4
    COLLATE utf8mb4_unicode_ci;

CREATE DATABASE IF NOT EXISTS ventas_analitico
    CHARACTER SET utf8mb4
    COLLATE utf8mb4_unicode_ci;

-- Usuario ETL: permisos mínimos necesarios para el pipeline
-- Permisos otorgados:
--   SELECT, INSERT, UPDATE, DELETE — operaciones de datos
--   DROP — requerido por MySQL 8 para ejecutar TRUNCATE TABLE
--          (el ETL limpia staging y analítico al inicio de cada ejecución)
-- No se otorga: CREATE, ALTER, INDEX, ni privilegios de administración.
-- Los scripts de creación de tablas (02, 03, 06) se ejecutan como root.
CREATE USER IF NOT EXISTS 'etl_usuario'@'localhost' IDENTIFIED BY 'CAMBIAR_PASSWORD_ETL';
GRANT SELECT, INSERT, UPDATE, DELETE, DROP ON ventas_staging.*   TO 'etl_usuario'@'localhost';
GRANT SELECT, INSERT, UPDATE, DELETE, DROP ON ventas_analitico.* TO 'etl_usuario'@'localhost';
GRANT SELECT                               ON ventas_externa.*   TO 'etl_usuario'@'localhost';

-- Usuario Dashboard: solo lectura sobre la base analítica
-- No puede leer staging ni la BD externa.
-- No puede escribir en ninguna base.
CREATE USER IF NOT EXISTS 'dashboard_usuario'@'localhost' IDENTIFIED BY 'CAMBIAR_PASSWORD_DASHBOARD';
GRANT SELECT ON ventas_analitico.* TO 'dashboard_usuario'@'localhost';

FLUSH PRIVILEGES;

SELECT 'Esquemas, usuario ETL y usuario Dashboard creados exitosamente.' AS Mensaje;
