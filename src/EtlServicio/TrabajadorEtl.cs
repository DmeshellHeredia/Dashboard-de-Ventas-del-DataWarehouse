using EtlServicio.Api;
using EtlServicio.BaseDatosExterna;
using EtlServicio.Configuracion;
using EtlServicio.Modelos;
using EtlServicio.Modelos.Staging;
using EtlServicio.Oltp;
using EtlServicio.Servicios;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EtlServicio;

public class TrabajadorEtl : BackgroundService
{
    private readonly ILogger<TrabajadorEtl>              _logger;
    private readonly ConfiguracionEtl                    _config;
    private readonly ILectorFuente                       _lector;
    private readonly ILectorOltp                         _lectorOltp;
    private readonly SembradorOltp                       _sembradorOltp;
    private readonly CargadorStaging                     _staging;
    private readonly TransformadorDatos                  _transformador;
    private readonly CargadorAnalitico                   _analitico;
    private readonly ServicioRegistroEtl                 _registro;
    private readonly ServicioReporteCalidadDatos         _reporteCalidad;
    private readonly ConfiguracionPruebaRendimiento      _configPrueba;
    private readonly PruebaRendimientoStaging            _pruebaStaging;
    private readonly PruebaRendimientoCompleta           _pruebaCompleta;
    private readonly ConfiguracionFuentesAdicionales     _configFuentes;
    private readonly IServicioApiVentas                  _apiVentas;
    private readonly IServicioBaseExterna                _baseExterna;

    public TrabajadorEtl(
        ILogger<TrabajadorEtl>          logger,
        ConfiguracionEtl                config,
        ILectorFuente                   lector,
        ILectorOltp                     lectorOltp,
        SembradorOltp                   sembradorOltp,
        CargadorStaging                 staging,
        TransformadorDatos              transformador,
        CargadorAnalitico               analitico,
        ServicioRegistroEtl             registro,
        ServicioReporteCalidadDatos     reporteCalidad,
        ConfiguracionPruebaRendimiento  configPrueba,
        PruebaRendimientoStaging        pruebaStaging,
        PruebaRendimientoCompleta       pruebaCompleta,
        ConfiguracionFuentesAdicionales configFuentes,
        IServicioApiVentas              apiVentas,
        IServicioBaseExterna            baseExterna)
    {
        _logger         = logger;
        _config         = config;
        _lector         = lector;
        _lectorOltp     = lectorOltp;
        _sembradorOltp  = sembradorOltp;
        _staging        = staging;
        _transformador  = transformador;
        _analitico      = analitico;
        _registro       = registro;
        _reporteCalidad = reporteCalidad;
        _configPrueba   = configPrueba;
        _pruebaStaging  = pruebaStaging;
        _pruebaCompleta = pruebaCompleta;
        _configFuentes  = configFuentes;
        _apiVentas      = apiVentas;
        _baseExterna    = baseExterna;
    }

    protected override async Task ExecuteAsync(CancellationToken cancelacion)
    {
        //  MODO SEMBRADO DEL OLTP (carga ventas_oltp desde CSV y termina)
        if (_config.SembrarOltpDesdeCsv)
        {
            _logger.LogInformation(
                ">>> Modo SEMBRADO OLTP activo. ETL normal omitido. <<<");
            await _sembradorOltp.EjecutarAsync();
            return;
        }

        //  MODO PRUEBA DE RENDIMIENTO
        if (_configPrueba.Habilitar)
        {
            if (_configPrueba.Modo == "Completa")
            {
                _logger.LogInformation(
                    ">>> Modo PRUEBA DE RENDIMIENTO COMPLETA (end-to-end) activo. ETL normal omitido. <<<");
                await _pruebaCompleta.EjecutarAsync();
            }
            else
            {
                _logger.LogInformation(
                    ">>> Modo PRUEBA DE RENDIMIENTO STAGING (solo inserción) activo. ETL normal omitido. <<<");
                await _pruebaStaging.EjecutarAsync();
            }
            return;
        }

        //  ETL NORMAL
        _logger.LogInformation("=== INICIO DEL PROCESO ETL ===");
        var cronometro = System.Diagnostics.Stopwatch.StartNew();

        int ejecucionId = await _registro.IniciarEjecucionAsync("ETL-Pipeline-Principal");
        _logger.LogInformation(">>> ID de ejecución ETL: {Id} <<<", ejecucionId);

        try
        {
            await EjecutarPipelineAsync(cancelacion, ejecucionId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error crítico en el proceso ETL");
            await _registro.MarcarErrorAsync(ejecucionId, ex.Message);
        }
        finally
        {
            cronometro.Stop();
            _logger.LogInformation(
                "=== FIN DEL PROCESO ETL — Tiempo total: {Segundos:F2}s ===",
                cronometro.Elapsed.TotalSeconds);
        }
    }

    private async Task EjecutarPipelineAsync(CancellationToken ct, int ejecucionId)
    {
        // FASE 1: EXTRACCIÓN — origen configurable (OLTP transaccional o CSV plano)
        List<ClienteStaging>      clientesCrudos;
        List<ProductoStaging>     productosCrudos;
        List<OrdenStaging>        ordenesCrudas;
        List<DetalleOrdenStaging> detallesCrudos;

        bool desdeOltp = _config.OrigenPrincipal.Equals("Oltp", StringComparison.OrdinalIgnoreCase);

        if (desdeOltp)
        {
            _logger.LogInformation("--- FASE 1: Extracción desde base TRANSACCIONAL (ventas_oltp) ---");

            clientesCrudos  = await _lectorOltp.LeerClientesAsync();
            productosCrudos = await _lectorOltp.LeerProductosAsync();
            ordenesCrudas   = await _lectorOltp.LeerOrdenesAsync();
            detallesCrudos  = await _lectorOltp.LeerDetalleOrdenesAsync();

            _logger.LogInformation(
                "OLTP: {C} clientes | {P} productos | {O} órdenes | {D} líneas detalle",
                clientesCrudos.Count, productosCrudos.Count, ordenesCrudas.Count, detallesCrudos.Count);
        }
        else
        {
            var ruta = _config.RutaArchivosCSV;
            _logger.LogInformation("--- FASE 1: Extracción desde CSV ---");

            clientesCrudos  = _lector.LeerClientes(Path.Combine(ruta, "clientes.csv"));
            productosCrudos = _lector.LeerProductos(Path.Combine(ruta, "productos.csv"));
            ordenesCrudas   = _lector.LeerOrdenes(Path.Combine(ruta, "ordenes.csv"));
            detallesCrudos  = _lector.LeerDetalleOrdenes(Path.Combine(ruta, "detalle_ordenes.csv"));

            _logger.LogInformation(
                "CSV: {C} clientes | {P} productos | {O} órdenes | {D} líneas detalle",
                clientesCrudos.Count, productosCrudos.Count, ordenesCrudas.Count, detallesCrudos.Count);
        }

        // FASE 1b: Fuente adicional — API REST de sucursal
        if (_configFuentes.EjecutarApi)
        {
            _logger.LogInformation("--- FASE 1b: Extracción desde API de sucursal adicional ---");
            await FusionarDesdeApiAsync(clientesCrudos, productosCrudos);
        }

        // FASE 1c: Fuente adicional — Base de datos externa
        if (_configFuentes.EjecutarBaseExterna)
        {
            _logger.LogInformation("--- FASE 1c: Extracción desde base de datos externa ---");
            await FusionarDesdeBaseExternaAsync(clientesCrudos, productosCrudos, ordenesCrudas, detallesCrudos);
        }

        int leidos = clientesCrudos.Count + productosCrudos.Count
                   + ordenesCrudas.Count  + detallesCrudos.Count;
        _logger.LogInformation("Total registros para staging: {N}", leidos);

        // FASE 2: CARGA A STAGING
        _logger.LogInformation("--- FASE 2: Carga a tablas de Staging ---");

        if (_config.LimpiarStagingAlInicio)
            await _staging.LimpiarStagingAsync();

        await _staging.CargarClientesAsync(clientesCrudos);
        await _staging.CargarProductosAsync(productosCrudos);
        await _staging.CargarOrdenesAsync(ordenesCrudas);
        await _staging.CargarDetalleOrdenesAsync(detallesCrudos);

        ct.ThrowIfCancellationRequested();

        // FASE 3: TRANSFORMACIÓN
        _logger.LogInformation("--- FASE 3: Transformación y limpieza ---");

        var (clientes,  statsClientes)  = _transformador.TransformarClientes(clientesCrudos);
        var (productos, statsProductos) = _transformador.TransformarProductos(productosCrudos);

        var clientesIds = clientes.Select(c => c.ClienteId).ToHashSet();
        var (ordenes, statsOrdenes) = _transformador.TransformarOrdenes(ordenesCrudas, clientesIds);

        var preciosPorProducto = productos.ToDictionary(p => p.ProductoId, p => p.Precio);
        var ordenesIds         = ordenes.Select(o => o.OrdenId).ToHashSet();
        var (detalles, statsDetalles) =
            _transformador.TransformarDetalleOrdenes(detallesCrudos, ordenesIds, preciosPorProducto);

        int validos    = statsClientes.Validos  + statsProductos.Validos +
                         statsOrdenes.Validos   + statsDetalles.Validos;
        int rechazados = statsClientes.RechazadosTotal  + statsProductos.RechazadosTotal +
                         statsOrdenes.RechazadosTotal   + statsDetalles.RechazadosTotal;
        _logger.LogInformation(
            "Registros válidos: {V} | Rechazados: {R}", validos, rechazados);

        // Generar reporte de calidad de datos
        var resultado = new ResultadoTransformacion
        {
            Clientes              = clientes,
            Productos             = productos,
            Ordenes               = ordenes,
            Detalles              = detalles,
            EstadisticasClientes  = statsClientes,
            EstadisticasProductos = statsProductos,
            EstadisticasOrdenes   = statsOrdenes,
            EstadisticasDetalles  = statsDetalles,
        };
        await _reporteCalidad.GenerarReporteAsync(resultado);

        ct.ThrowIfCancellationRequested();

        // FASE 4: CARGA ANALÍTICA
        _logger.LogInformation("--- FASE 4: Carga a base analítica ---");

        await _analitico.LimpiarAnaliticoAsync();
        await _analitico.CargarClientesAsync(clientes);
        await _analitico.CargarProductosAsync(productos);
        await _analitico.CargarTiempoAsync(ordenes);   // dim_tiempo antes de fact_ordenes (FK fecha_id)
        await _analitico.CargarOrdenesAsync(ordenes);
        await _analitico.CargarDetalleOrdenesAsync(detalles);

        _logger.LogInformation("--- Pipeline ETL completado exitosamente ---");
        _logger.LogInformation(
            "Resumen: {C} clientes | {P} productos | {O} órdenes | {D} líneas detalle",
            clientes.Count, productos.Count, ordenes.Count, detalles.Count);

        //  TRAZABILIDAD: Marcar COMPLETADO
        await _registro.MarcarCompletadoAsync(ejecucionId, leidos, validos, rechazados);
    }

    /// Fusiona clientes y productos desde la API de sucursal adicional.
    /// Solo agrega IDs que no existen en los CSV.
    private async Task FusionarDesdeApiAsync(
        List<ClienteStaging>  clientesCrudos,
        List<ProductoStaging> productosCrudos)
    {
        var idsClientesCsv  = clientesCrudos.Select(c => c.ClienteId).ToHashSet();
        var idsProductosCsv = productosCrudos.Select(p => p.ProductoId).ToHashSet();

        var clientesApi  = await _apiVentas.ObtenerClientesAsync();
        var productosApi = await _apiVentas.ObtenerProductosAsync();

        int clientesAgregados = 0;
        foreach (var dto in clientesApi)
        {
            if (idsClientesCsv.Contains(dto.ClienteId)) continue;
            clientesCrudos.Add(new ClienteStaging
            {
                ClienteId   = dto.ClienteId,
                Nombre      = dto.Nombre,
                Apellido    = dto.Apellido,
                Correo      = dto.Correo,
                Telefono    = dto.Telefono,
                Ciudad      = dto.Ciudad,
                Pais        = dto.Pais,
                EstadoCarga = "CARGADO",
            });
            clientesAgregados++;
        }

        int productosAgregados = 0;
        foreach (var dto in productosApi)
        {
            if (idsProductosCsv.Contains(dto.ProductoId)) continue;
            productosCrudos.Add(new ProductoStaging
            {
                ProductoId     = dto.ProductoId,
                NombreProducto = dto.NombreProducto,
                Categoria      = dto.Categoria,
                Precio         = dto.Precio,
                Existencias    = dto.Existencias,
                EstadoCarga    = "CARGADO",
            });
            productosAgregados++;
        }

        _logger.LogInformation(
            "API sucursal: +{C} clientes nuevos | +{P} productos nuevos fusionados",
            clientesAgregados, productosAgregados);
    }

    /// Fusiona órdenes y líneas de detalle desde la base de datos externa.
    /// Los clientes y productos nuevos se añaden como registros mínimos de staging.
    private async Task FusionarDesdeBaseExternaAsync(
        List<ClienteStaging>      clientesCrudos,
        List<ProductoStaging>     productosCrudos,
        List<OrdenStaging>        ordenesCrudas,
        List<DetalleOrdenStaging> detallesCrudos)
    {
        var ventas = await _baseExterna.ObtenerVentasAsync();
        if (ventas.Count == 0) return;

        var idsOrdenesExistentes   = ordenesCrudas.Select(o => o.OrdenId).ToHashSet();
        var idsClientesExistentes  = clientesCrudos.Select(c => c.ClienteId).ToHashSet();
        var idsProductosExistentes = productosCrudos.Select(p => p.ProductoId).ToHashSet();

        int ordenesAgregadas  = 0;
        int detallesAgregados = 0;
        int clientesAgregados = 0;
        int productosAgregados = 0;

        foreach (var venta in ventas)
        {
            // Agregar cliente si es desconocido
            if (!idsClientesExistentes.Contains(venta.ClienteId))
            {
                clientesCrudos.Add(new ClienteStaging
                {
                    ClienteId   = venta.ClienteId,
                    Nombre      = $"Cliente-{venta.ClienteId}",
                    Apellido    = venta.Sucursal,
                    Correo      = $"cliente{venta.ClienteId}@externo.local",
                    Telefono    = string.Empty,
                    Ciudad      = venta.Sucursal,
                    Pais        = "Externo",
                    EstadoCarga = "CARGADO",
                });
                idsClientesExistentes.Add(venta.ClienteId);
                clientesAgregados++;
            }

            // Agregar producto si es desconocido
            if (!idsProductosExistentes.Contains(venta.ProductoId))
            {
                productosCrudos.Add(new ProductoStaging
                {
                    ProductoId     = venta.ProductoId,
                    NombreProducto = $"Producto-{venta.ProductoId}",
                    Categoria      = "Externo",
                    Precio         = venta.PrecioUnit,
                    Existencias    = 0,
                    EstadoCarga    = "CARGADO",
                });
                idsProductosExistentes.Add(venta.ProductoId);
                productosAgregados++;
            }

            // Agregar orden si es nueva
            if (!idsOrdenesExistentes.Contains(venta.OrdenId))
            {
                ordenesCrudas.Add(new OrdenStaging
                {
                    OrdenId     = venta.OrdenId,
                    ClienteId   = venta.ClienteId,
                    FechaOrden  = venta.FechaOrden.ToString("yyyy-MM-dd"),
                    Estado      = venta.Estado,
                    EstadoCarga = "CARGADO",
                });
                idsOrdenesExistentes.Add(venta.OrdenId);
                ordenesAgregadas++;
            }

            // Siempre agregar la línea de detalle
            detallesCrudos.Add(new DetalleOrdenStaging
            {
                OrdenId        = venta.OrdenId,
                ProductoId     = venta.ProductoId,
                Cantidad       = venta.Cantidad,
                PrecioTotalCsv = venta.Total,
                EstadoCarga    = "CARGADO",
            });
            detallesAgregados++;
        }

        _logger.LogInformation(
            "Base externa: +{O} órdenes | +{D} líneas detalle | +{C} clientes nuevos | +{P} productos nuevos fusionados",
            ordenesAgregadas, detallesAgregados, clientesAgregados, productosAgregados);
    }
}
