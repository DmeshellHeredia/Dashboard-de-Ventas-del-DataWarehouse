using System.Diagnostics;
using System.Text;
using EtlServicio.Configuracion;
using EtlServicio.Modelos.Staging;
using Microsoft.Extensions.Logging;
using MySql.Data.MySqlClient;

namespace EtlServicio.Servicios;

/// Prueba de rendimiento end-to-end: generación sintética → staging → transformación → analítico.
/// Usa bases separadas (ventas_staging_perf / ventas_analitico_perf) para no tocar datos reales.
/// Requisito previo: ejecutar sql/mysql/07_crear_bases_perf.sql como root una sola vez.
public class PruebaRendimientoCompleta
{
    private readonly ILogger<PruebaRendimientoCompleta> _logger;
    private readonly ILoggerFactory                      _loggerFactory;
    private readonly ConfiguracionPruebaRendimiento      _configPrueba;
    private readonly ConfiguracionEtl                    _config;
    private readonly TransformadorDatos                  _transformador;

    public PruebaRendimientoCompleta(
        ILogger<PruebaRendimientoCompleta> logger,
        ILoggerFactory                      loggerFactory,
        ConfiguracionPruebaRendimiento      configPrueba,
        ConfiguracionEtl                    config,
        TransformadorDatos                  transformador)
    {
        _logger        = logger;
        _loggerFactory = loggerFactory;
        _configPrueba  = configPrueba;
        _config        = config;
        _transformador = transformador;
    }

    public async Task<ResultadoPruebaCompleta> EjecutarAsync()
    {
        if (string.IsNullOrWhiteSpace(_configPrueba.CadenaConexionStagingPerf) ||
            string.IsNullOrWhiteSpace(_configPrueba.CadenaConexionAnaliticoPerf))
        {
            throw new InvalidOperationException(
                "PruebasRendimiento.CadenaConexionStagingPerf y CadenaConexionAnaliticoPerf " +
                "deben configurarse en appsettings.json para ejecutar el modo Completa. " +
                "Ver documentos/GUIA_PRUEBAS.md para instrucciones.");
        }

        int objetivo    = _configPrueba.CantidadObjetivoRegistros;
        var metaMax     = TimeSpan.FromMinutes(5);
        int nClientes   = Math.Max(1_000, objetivo / 100);
        int nProductos  = Math.Max(200,   objetivo / 500);
        int nOrdenes    = objetivo / 5;
        const int detallesPorOrden = 4;

        _logger.LogInformation(
            "=== INICIO PRUEBA RENDIMIENTO COMPLETA — objetivo {N:N0} registros ===", objetivo);
        _logger.LogInformation(
            "Distribución: {C:N0} clientes | {P:N0} productos | {O:N0} órdenes | {D:N0} detalles",
            nClientes, nProductos, nOrdenes, nOrdenes * detallesPorOrden);
        _logger.LogInformation(
            "Bases separadas: ventas_staging_perf / ventas_analitico_perf (datos reales intactos)");

        // Preparar tablas en bases separadas
        await PrepararTablasAsync(
            _configPrueba.CadenaConexionStagingPerf,
            _configPrueba.CadenaConexionAnaliticoPerf);

        // Instanciar cargadores apuntando a las bases perf, no a las reales
        var stagingPerf  = new CargadorStaging(
            _loggerFactory.CreateLogger<CargadorStaging>(),
            _configPrueba.CadenaConexionStagingPerf,
            _config.TamanioLote);
        var analiticoPerf = new CargadorAnalitico(
            _loggerFactory.CreateLogger<CargadorAnalitico>(),
            _configPrueba.CadenaConexionAnaliticoPerf,
            _config.TamanioLote);

        //  FASE 0: GENERACIÓN 
        var swTotal = Stopwatch.StartNew();
        var swFase  = Stopwatch.StartNew();

        var (clientes, productos, ordenes, detalles) =
            GenerarDatosSinteticos(nClientes, nProductos, nOrdenes, detallesPorOrden);
        int totalGenerado = clientes.Count + productos.Count + ordenes.Count + detalles.Count;

        var tGeneracion = swFase.Elapsed;
        _logger.LogInformation(
            "Generación: {N:N0} registros en memoria en {T:F2}s", totalGenerado, tGeneracion.TotalSeconds);

        //  FASE 1: CARGA STAGING 
        await stagingPerf.LimpiarStagingAsync();
        swFase.Restart();

        await stagingPerf.CargarClientesAsync(clientes);
        await stagingPerf.CargarProductosAsync(productos);
        await stagingPerf.CargarOrdenesAsync(ordenes);
        await stagingPerf.CargarDetalleOrdenesAsync(detalles);

        var tStaging = swFase.Elapsed;
        _logger.LogInformation("Staging: {T:F2}s", tStaging.TotalSeconds);

        //  FASE 2: TRANSFORMACIÓN 
        swFase.Restart();

        var (clientesV, statsC) = _transformador.TransformarClientes(clientes);
        var (productosV, statsP) = _transformador.TransformarProductos(productos);

        var clienteIds = clientesV.Select(c => c.ClienteId).ToHashSet();
        var (ordenesV, statsO) = _transformador.TransformarOrdenes(ordenes, clienteIds);

        var preciosPorProducto = productosV.ToDictionary(p => p.ProductoId, p => p.Precio);
        var ordenIds           = ordenesV.Select(o => o.OrdenId).ToHashSet();
        var (detallesV, statsD) = _transformador.TransformarDetalleOrdenes(detalles, ordenIds, preciosPorProducto);

        var tTransformacion = swFase.Elapsed;
        int totalValidos = statsC.Validos + statsP.Validos + statsO.Validos + statsD.Validos;
        _logger.LogInformation(
            "Transformación: {V:N0} válidos de {T:N0} en {Ts:F2}s. Dif. precio: {D:N0}",
            totalValidos, totalGenerado, tTransformacion.TotalSeconds, statsD.DiferenciasPrecio);

        //  FASE 3: CARGA ANALÍTICA 
        await analiticoPerf.LimpiarAnaliticoAsync();
        swFase.Restart();

        await analiticoPerf.CargarClientesAsync(clientesV);
        await analiticoPerf.CargarProductosAsync(productosV);
        await analiticoPerf.CargarTiempoAsync(ordenesV);   // dim_tiempo antes de fact_ordenes (FK)
        await analiticoPerf.CargarOrdenesAsync(ordenesV);
        await analiticoPerf.CargarDetalleOrdenesAsync(detallesV);

        var tAnalitico = swFase.Elapsed;
        swTotal.Stop();

        _logger.LogInformation("Analítico: {T:F2}s", tAnalitico.TotalSeconds);

        var tPipeline = tStaging + tTransformacion + tAnalitico;
        int rpsPipeline = tPipeline.TotalSeconds > 0
            ? (int)(totalGenerado / tPipeline.TotalSeconds) : 0;

        var resultado = new ResultadoPruebaCompleta
        {
            FechaEjecucion     = DateTime.Now,
            NombreMaquina      = Environment.MachineName,
            NClientes          = clientes.Count,
            NProductos         = productos.Count,
            NOrdenes           = ordenes.Count,
            NDetalles          = detalles.Count,
            TotalRegistros     = totalGenerado,
            ValidosTotal       = totalValidos,
            DiferenciasPrecio  = statsD.DiferenciasPrecio,
            TiempoGeneracion   = tGeneracion,
            TiempoStaging      = tStaging,
            TiempoTransformacion = tTransformacion,
            TiempoAnalitico    = tAnalitico,
            TiempoTotal        = swTotal.Elapsed,
            TiempoPipeline     = tPipeline,
            RegistrosPorSegundo = rpsPipeline,
            TamanioLote        = _config.TamanioLote,
            CumpleMeta         = swTotal.Elapsed < metaMax,
        };

        _logger.LogInformation(
            "=== RESULTADO COMPLETO: {N:N0} reg. | Pipeline: {TP:F2}s | Total: {TT:F2}s | {RPS:N0} reg/s | {Meta} ===",
            totalGenerado,
            tPipeline.TotalSeconds,
            swTotal.Elapsed.TotalSeconds,
            rpsPipeline,
            resultado.CumpleMeta ? "APROBADO ✓" : "FALLIDO ✗");

        await GenerarReporteAsync(resultado);
        return resultado;
    }

    //  Generación de datos sintéticos coherentes 

    private static (List<ClienteStaging>, List<ProductoStaging>, List<OrdenStaging>, List<DetalleOrdenStaging>)
        GenerarDatosSinteticos(int nClientes, int nProductos, int nOrdenes, int detallesPorOrden)
    {
        var rng      = new Random(42);
        var paises   = new[] { "México", "Argentina", "Colombia", "España", "Chile", "Perú", "Brasil" };
        var ciudades = new[] { "Ciudad de México", "Buenos Aires", "Bogotá", "Madrid", "Santiago",
                               "Lima", "São Paulo", "Monterrey", "Córdoba", "Medellín" };
        var categorias  = new[] { "Electrónica", "Ropa", "Hogar", "Deportes", "Alimentos", "Libros" };
        var estados     = new[] { "Shipped", "Delivered", "Pending", "Cancelled" };
        var pesosEstado = new[] { 35, 35, 15, 15 };

        // IDs en rangos que no colisionan con datos reales (CSV 1-5000, API 90001+, externo 80001+)
        const int baseCliente  = 500_001;
        const int baseProducto = 600_001;
        const int baseOrden    = 700_001;

        // Clientes
        var clientes = new List<ClienteStaging>(nClientes);
        for (int i = 0; i < nClientes; i++)
        {
            clientes.Add(new ClienteStaging
            {
                ClienteId = baseCliente + i,
                Nombre    = $"NomPerf{i + 1}",
                Apellido  = $"ApePerf{i + 1}",
                Correo    = $"perf{i + 1}@sintetico.test",
                Telefono  = $"+52{rng.Next(1_000_000_000, 1_999_999_999)}",
                Ciudad    = ciudades[rng.Next(ciudades.Length)],
                Pais      = paises[rng.Next(paises.Length)],
            });
        }

        // Productos con precios de catálogo definidos
        var productos = new List<ProductoStaging>(nProductos);
        for (int i = 0; i < nProductos; i++)
        {
            productos.Add(new ProductoStaging
            {
                ProductoId     = baseProducto + i,
                NombreProducto = $"ProductoPerf{i + 1}",
                Categoria      = categorias[rng.Next(categorias.Length)],
                Precio         = Math.Round((decimal)(rng.NextDouble() * 490 + 10), 2),
                Existencias    = rng.Next(0, 500),
            });
        }

        // Tabla de precios para generar PrecioTotalCsv con discrepancias intencionales
        var precios = productos.ToDictionary(p => p.ProductoId, p => p.Precio);

        // Órdenes con estados distribuidos y fechas variadas
        var ordenes = new List<OrdenStaging>(nOrdenes);
        var fechaBase   = new DateTime(2022, 1, 1);
        int diasRango   = (new DateTime(2024, 12, 31) - fechaBase).Days;
        int acumulado   = 0;

        for (int i = 0; i < nOrdenes; i++)
        {
            var estado = SeleccionarPonderado(rng, estados, pesosEstado);
            ordenes.Add(new OrdenStaging
            {
                OrdenId    = baseOrden + i,
                ClienteId  = baseCliente + rng.Next(nClientes),
                FechaOrden = fechaBase.AddDays(rng.Next(diasRango)).ToString("yyyy-MM-dd"),
                Estado     = estado,
            });
            acumulado += pesosEstado[Array.IndexOf(estados, estado)];
        }

        // Detalles: detallesPorOrden por cada orden, cada uno con producto válido
        var detalles = new List<DetalleOrdenStaging>(nOrdenes * detallesPorOrden);
        for (int i = 0; i < nOrdenes; i++)
        {
            int ordenId = baseOrden + i;
            for (int d = 0; d < detallesPorOrden; d++)
            {
                int    productoIdx = rng.Next(nProductos);
                int    productoId  = baseProducto + productoIdx;
                int    cantidad    = rng.Next(1, 6);
                decimal precioReal = precios[productoId] * cantidad;
                // 20% de filas tienen PrecioTotalCsv incorrecto (genera DiferenciasPrecio)
                decimal precioCsv  = rng.Next(100) < 20
                    ? Math.Round(precioReal * (decimal)(0.85 + rng.NextDouble() * 0.3), 2)
                    : precioReal;

                detalles.Add(new DetalleOrdenStaging
                {
                    OrdenId        = ordenId,
                    ProductoId     = productoId,
                    Cantidad       = cantidad,
                    PrecioTotalCsv = precioCsv,
                });
            }
        }

        return (clientes, productos, ordenes, detalles);
    }

    private static string SeleccionarPonderado(Random rng, string[] opciones, int[] pesos)
    {
        int total = pesos.Sum();
        int r = rng.Next(total);
        int acum = 0;
        for (int i = 0; i < opciones.Length; i++)
        {
            acum += pesos[i];
            if (r < acum) return opciones[i];
        }
        return opciones[^1];
    }

    //  DDL: crear tablas perf si no existen 

    private static async Task PrepararTablasAsync(string connStaging, string connAnalitico)
    {
        await using (var conn = new MySqlConnection(connStaging))
        {
            await conn.OpenAsync();
            foreach (var ddl in DdlStaging())
                await EjecutarDdlAsync(conn, ddl);
        }
        await using (var conn = new MySqlConnection(connAnalitico))
        {
            await conn.OpenAsync();
            foreach (var ddl in DdlAnalitico())
                await EjecutarDdlAsync(conn, ddl);
        }
    }

    private static async Task EjecutarDdlAsync(MySqlConnection conn, string sql)
    {
        await using var cmd = new MySqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }

    private static IEnumerable<string> DdlStaging() => new[]
    {
        @"CREATE TABLE IF NOT EXISTS stg_clientes (
            id INT NOT NULL AUTO_INCREMENT,
            cliente_id INT, nombre VARCHAR(100), apellido VARCHAR(100),
            correo VARCHAR(200), telefono VARCHAR(50), ciudad VARCHAR(100), pais VARCHAR(100),
            archivo_origen VARCHAR(255) NOT NULL DEFAULT 'sintetico',
            fecha_carga DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
            estado_carga VARCHAR(20) NOT NULL DEFAULT 'CARGADO', error_detalle TEXT,
            PRIMARY KEY (id)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4",

        @"CREATE TABLE IF NOT EXISTS stg_productos (
            id INT NOT NULL AUTO_INCREMENT,
            producto_id INT, nombre_producto VARCHAR(200), categoria VARCHAR(100),
            precio DECIMAL(12,2), existencias INT,
            archivo_origen VARCHAR(255) NOT NULL DEFAULT 'sintetico',
            fecha_carga DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
            estado_carga VARCHAR(20) NOT NULL DEFAULT 'CARGADO', error_detalle TEXT,
            PRIMARY KEY (id)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4",

        @"CREATE TABLE IF NOT EXISTS stg_ordenes (
            id INT NOT NULL AUTO_INCREMENT,
            orden_id INT, cliente_id INT, fecha_orden VARCHAR(50), estado VARCHAR(50),
            archivo_origen VARCHAR(255) NOT NULL DEFAULT 'sintetico',
            fecha_carga DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
            estado_carga VARCHAR(20) NOT NULL DEFAULT 'CARGADO', error_detalle TEXT,
            PRIMARY KEY (id)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4",

        @"CREATE TABLE IF NOT EXISTS stg_detalle_ordenes (
            id INT NOT NULL AUTO_INCREMENT,
            orden_id INT, producto_id INT, cantidad INT, precio_total_csv DECIMAL(12,2),
            archivo_origen VARCHAR(255) NOT NULL DEFAULT 'sintetico',
            fecha_carga DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
            estado_carga VARCHAR(20) NOT NULL DEFAULT 'CARGADO', error_detalle TEXT,
            PRIMARY KEY (id)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4",
    };

    private static IEnumerable<string> DdlAnalitico() => new[]
    {
        @"CREATE TABLE IF NOT EXISTS dim_clientes (
            cliente_id INT NOT NULL,
            nombre VARCHAR(100) NOT NULL, apellido VARCHAR(100) NOT NULL,
            nombre_completo VARCHAR(201) GENERATED ALWAYS AS (CONCAT(nombre,' ',apellido)) STORED,
            correo VARCHAR(200), telefono VARCHAR(50), ciudad VARCHAR(100), pais VARCHAR(100),
            fecha_carga DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
            PRIMARY KEY (cliente_id)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4",

        @"CREATE TABLE IF NOT EXISTS dim_productos (
            producto_id INT NOT NULL, nombre_producto VARCHAR(200) NOT NULL,
            categoria VARCHAR(100) NOT NULL, precio DECIMAL(12,2) NOT NULL,
            existencias INT NOT NULL DEFAULT 0,
            fecha_carga DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
            PRIMARY KEY (producto_id),
            INDEX idx_categoria (categoria)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4",

        @"CREATE TABLE IF NOT EXISTS dim_tiempo (
            fecha_id INT NOT NULL, fecha DATE NOT NULL, anio SMALLINT NOT NULL,
            trimestre TINYINT NOT NULL, mes TINYINT NOT NULL, nombre_mes VARCHAR(15) NOT NULL,
            dia TINYINT NOT NULL, dia_semana TINYINT NOT NULL, nombre_dia VARCHAR(15) NOT NULL,
            PRIMARY KEY (fecha_id),
            INDEX idx_anio_mes (anio, mes)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4",

        @"CREATE TABLE IF NOT EXISTS fact_ordenes (
            orden_id INT NOT NULL, cliente_id INT NOT NULL, fecha_id INT NOT NULL,
            fecha_orden DATE NOT NULL, estado VARCHAR(50) NOT NULL,
            fecha_carga DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
            PRIMARY KEY (orden_id),
            INDEX idx_cliente (cliente_id), INDEX idx_fecha (fecha_orden),
            INDEX idx_fecha_id (fecha_id), INDEX idx_estado (estado),
            CONSTRAINT fk_po_cliente FOREIGN KEY (cliente_id) REFERENCES dim_clientes(cliente_id),
            CONSTRAINT fk_po_tiempo  FOREIGN KEY (fecha_id)   REFERENCES dim_tiempo(fecha_id)
            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4",

        @"CREATE TABLE IF NOT EXISTS fact_detalle_ordenes (
            id INT NOT NULL AUTO_INCREMENT,
            orden_id INT NOT NULL, producto_id INT NOT NULL,
            cantidad INT NOT NULL, precio_unit DECIMAL(12,2) NOT NULL,
            total DECIMAL(14,2) GENERATED ALWAYS AS (cantidad * precio_unit) STORED,
            fecha_carga DATETIME NOT NULL DEFAULT CURRENT_TIMESTAMP,
            PRIMARY KEY (id),
            INDEX idx_orden (orden_id), INDEX idx_producto (producto_id),
            CONSTRAINT fk_pdo_orden    FOREIGN KEY (orden_id)    REFERENCES fact_ordenes(orden_id),
            CONSTRAINT fk_pdo_producto FOREIGN KEY (producto_id) REFERENCES dim_productos(producto_id)
            ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4",
    };

    //   Generación del reporte 

    private async Task GenerarReporteAsync(ResultadoPruebaCompleta r)
    {
        var dirProyecto = Path.GetFullPath(Path.Combine(_config.RutaArchivosCSV, "../.."));
        var ruta = Path.Combine(dirProyecto, "reportes", "reporte_prueba_rendimiento_completa.md");
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);

        var sb = new StringBuilder();
        sb.AppendLine("# Reporte de Prueba de Rendimiento — Pipeline Completo (end-to-end)");
        sb.AppendLine();
        sb.AppendLine($"> Generado: {r.FechaEjecucion:yyyy-MM-dd HH:mm:ss}  |  Máquina: `{r.NombreMaquina}`");
        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine();

        sb.AppendLine("## Configuración");
        sb.AppendLine();
        sb.AppendLine("| Parámetro | Valor |");
        sb.AppendLine("|-----------|-------|");
        sb.AppendLine($"| Tamaño de lote | {r.TamanioLote:N0} registros/lote |");
        sb.AppendLine($"| Bases utilizadas | `ventas_staging_perf` / `ventas_analitico_perf` |");
        sb.AppendLine($"| Datos reales contaminados | **No** (bases separadas) |");
        sb.AppendLine();

        sb.AppendLine("## Volumen de datos generados");
        sb.AppendLine();
        sb.AppendLine("| Entidad | Registros generados | Registros válidos |");
        sb.AppendLine("|---------|--------------------:|------------------:|");
        sb.AppendLine($"| Clientes   | {r.NClientes:N0}  | {r.NClientes:N0} |");
        sb.AppendLine($"| Productos  | {r.NProductos:N0} | {r.NProductos:N0} |");
        sb.AppendLine($"| Órdenes    | {r.NOrdenes:N0}   | {r.NOrdenes:N0} |");
        sb.AppendLine($"| Detalles   | {r.NDetalles:N0}  | {r.NDetalles:N0} |");
        sb.AppendLine($"| **Total**  | **{r.TotalRegistros:N0}** | **{r.ValidosTotal:N0}** |");
        sb.AppendLine();
        sb.AppendLine($"Diferencias de precio detectadas (CSV ≠ catálogo): **{r.DiferenciasPrecio:N0}** " +
                      $"({(r.NDetalles > 0 ? 100.0 * r.DiferenciasPrecio / r.NDetalles : 0):F1}% de detalles)");
        sb.AppendLine();

        sb.AppendLine("## Tiempos por fase");
        sb.AppendLine();
        sb.AppendLine("| Fase | Tiempo |");
        sb.AppendLine("|------|-------:|");
        sb.AppendLine($"| Generación en memoria | {r.TiempoGeneracion.TotalSeconds:F2} s |");
        sb.AppendLine($"| Carga staging         | {r.TiempoStaging.TotalSeconds:F2} s |");
        sb.AppendLine($"| Transformación        | {r.TiempoTransformacion.TotalSeconds:F2} s |");
        sb.AppendLine($"| Carga analítico       | {r.TiempoAnalitico.TotalSeconds:F2} s |");
        sb.AppendLine($"| **Pipeline total**    | **{r.TiempoPipeline.TotalSeconds:F2} s** |");
        sb.AppendLine($"| Tiempo total (incl. generación) | {r.TiempoTotal.TotalSeconds:F2} s |");
        sb.AppendLine();

        sb.AppendLine("## Métricas de rendimiento");
        sb.AppendLine();
        sb.AppendLine("| Métrica | Valor |");
        sb.AppendLine("|---------|------:|");
        sb.AppendLine($"| Registros por segundo (pipeline) | {r.RegistrosPorSegundo:N0} reg/s |");
        sb.AppendLine($"| Meta establecida | < 300 s (5 minutos) |");
        double margen = 300.0 - r.TiempoTotal.TotalSeconds;
        sb.AppendLine($"| Margen vs meta | {(margen >= 0 ? $"✅ {margen:F2} s disponibles" : $"❌ {Math.Abs(margen):F2} s sobre el límite")} |");
        sb.AppendLine();

        sb.AppendLine("## Veredicto");
        sb.AppendLine();
        if (r.CumpleMeta)
        {
            double pct = (1.0 - r.TiempoTotal.TotalSeconds / 300.0) * 100.0;
            sb.AppendLine($"> ✅ **CUMPLE LA META.** {r.TotalRegistros:N0} registros procesados en " +
                          $"{r.TiempoTotal.TotalSeconds:F2} s — {pct:F1}% por debajo del límite de 300 s.");
        }
        else
        {
            sb.AppendLine($"> ❌ **NO CUMPLE LA META.** El proceso tardó {r.TiempoTotal.TotalSeconds:F2} s " +
                          $"({Math.Abs(300.0 - r.TiempoTotal.TotalSeconds):F2} s sobre el límite de 300 s).");
        }
        sb.AppendLine();

        sb.AppendLine("## Limitaciones de esta prueba");
        sb.AppendLine();
        sb.AppendLine("- Los datos son **100% sintéticos** (IDs > 500 000, correos `@sintetico.test`). " +
                      "No representan el volumen ni la distribución real de un sistema de producción.");
        sb.AppendLine("- La prueba corre en **localhost**. En producción con red, la latencia MySQL " +
                      "aumentaría los tiempos de staging y analítico.");
        sb.AppendLine("- La transformación es **en memoria** (sin I/O de disco). El tiempo de transformación " +
                      "es marginal respecto a las fases de base de datos.");
        sb.AppendLine("- No mide **carga concurrente** (múltiples procesos ETL simultáneos).");
        sb.AppendLine("- Los datos sintéticos son **100% válidos** por construcción. " +
                      "En producción, el porcentaje de rechazados reduciría el volumen analítico.");
        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine();
        sb.AppendLine("*Para volver al ETL normal: `PruebasRendimiento:Habilitar = false` en `appsettings.json`.*");

        await File.WriteAllTextAsync(ruta, sb.ToString(), Encoding.UTF8);
        _logger.LogInformation("Reporte de rendimiento completo generado: {Ruta}", ruta);
    }
}

public class ResultadoPruebaCompleta
{
    public DateTime FechaEjecucion       { get; set; }
    public string   NombreMaquina        { get; set; } = string.Empty;
    public int      NClientes            { get; set; }
    public int      NProductos           { get; set; }
    public int      NOrdenes             { get; set; }
    public int      NDetalles            { get; set; }
    public int      TotalRegistros       { get; set; }
    public int      ValidosTotal         { get; set; }
    public int      DiferenciasPrecio    { get; set; }
    public TimeSpan TiempoGeneracion     { get; set; }
    public TimeSpan TiempoStaging        { get; set; }
    public TimeSpan TiempoTransformacion { get; set; }
    public TimeSpan TiempoAnalitico      { get; set; }
    public TimeSpan TiempoPipeline       { get; set; }
    public TimeSpan TiempoTotal          { get; set; }
    public int      RegistrosPorSegundo  { get; set; }
    public int      TamanioLote          { get; set; }
    public bool     CumpleMeta           { get; set; }
}
