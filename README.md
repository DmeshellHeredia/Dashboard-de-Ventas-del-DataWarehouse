# Dashboard de Ventas del Data Warehouse (.NET 8)

Tablero web de **indicadores de ventas** desarrollado en **ASP.NET Core MVC (.NET 8)** con
**Chart.js**. Se conecta a la base de datos analítica MySQL `ventas_analitico` (esquema
estrella) y muestra los KPIs del negocio a partir de vistas SQL.

> La especificación del proyecto permite el dashboard en **Power BI o ASP.NET Core**
> (SRS §2.4; Proyecto §3.3). Esta entrega usa ASP.NET Core + Chart.js, una opción aceptada.

El proyecto incluye además el Worker Service ETL que **puebla** el almacén, para que el
dashboard tenga datos reales que mostrar.

---

## Indicadores que muestra

| Página | Indicadores |
|---|---|
| **Dashboard (Ventas)** | Ingresos confirmados, órdenes confirmadas, clientes con compras, ticket promedio; evolución mensual, ingresos por categoría, Top 10 productos, participación por categoría, crecimiento mensual, Top 10 ciudades, ingresos por trimestre, distribución de órdenes por estado |
| **Clientes** | Total de clientes, clientes activos, ingresos totales, país principal, listado con ingresos por cliente |
| **Productos** | Total de productos, categorías, unidades vendidas, ingresos; catálogo y productos sin rotación |
| **Reporte** | Historial de ejecuciones del ETL (leídos / válidos / rechazados) |
| **Configuración** | Estado del sistema y prueba de conexión a `ventas_analitico` |

**Regla de negocio:** solo las órdenes `Shipped` y `Delivered` cuentan como **ingreso real**;
`Pending` y `Cancelled` no. La regla se centraliza en la vista base `vw_detalle_ventas_validas`,
de la que derivan las vistas de ingresos que consume el dashboard.

---

## Cómo se conecta a los datos

El dashboard (`dashboard/`) usa **ADO.NET (`MySqlConnection`)** con un usuario de **solo
lectura** y consulta las **vistas** (`vw_*`) definidas en `sql/mysql/04_crear_vistas.sql` y
`sql/mysql/09_vistas_complementarias.sql`, construidas sobre el esquema estrella
(`dim_clientes`, `dim_productos`, `dim_tiempo`, `fact_ordenes`, `fact_detalle_ordenes`).

---

## Estructura

```
dashboard/              Tablero web ASP.NET Core MVC + Chart.js  >>> ENTREGA <<<
  Controllers/          Ventas, Clientes, Productos, Reporte, Configuracion
  Services/             Acceso a datos (lee las vistas vw_* de ventas_analitico)
  Views/                Vistas Razor + gráficos Chart.js
src/
  EtlServicio/          Worker Service .NET 8 que puebla el Data Warehouse
  ApiVentas/            API REST local (una de las fuentes del ETL)
datos/crudos/           Archivos CSV de origen
sql/mysql/              Scripts de bases, tablas y vistas (KPIs)
tests/                  Pruebas unitarias e integración
```

---

## Cómo ejecutar

**Requisitos:** .NET 8 SDK y MySQL 8.

1. **Crear las bases de datos** (como `root`), en orden: `01`, `02`, `03`, `04` (vistas),
   `06`, `08`, `09` (vistas complementarias) de `sql/mysql/`.

2. **Configurar credenciales:** copiar los `appsettings.example.json` →  `appsettings.json`
   en `src/EtlServicio/` y en `dashboard/`, y completar las cadenas de conexión.

3. **Poblar el almacén** ejecutando el ETL (así el dashboard tendrá datos):
   ```bash
   dotnet run --project src/EtlServicio
   ```

4. **Levantar el dashboard:**
   ```bash
   dotnet run --project dashboard
   ```
   Abrir el navegador en **http://localhost:5238**.

---

## Notas

- Motor de datos: **MySQL** con **ADO.NET** (no se usa EF Core).
- El dashboard es de **solo lectura** sobre `ventas_analitico`.
- Las credenciales nunca se versionan: `.gitignore` excluye `appsettings.json`.
