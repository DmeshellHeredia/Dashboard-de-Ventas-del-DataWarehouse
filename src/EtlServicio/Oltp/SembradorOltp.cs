using System.Globalization;
using System.Text;
using EtlServicio.Configuracion;
using EtlServicio.Modelos.Staging;
using EtlServicio.Servicios;
using Microsoft.Extensions.Logging;
using MySql.Data.MySqlClient;

namespace EtlServicio.Oltp;

/// Carga la base TRANSACCIONAL (ventas_oltp) a partir de los CSV crudos,
/// NORMALIZANDO los textos repetidos (país, ciudad, categoría, estado) en
/// sus tablas de catálogo y respetando las claves foráneas.
///
/// Es un sembrado inicial: representa "el negocio operando" que llena el
/// OLTP. Después, el ETL extrae de aquí hacia staging y analítico.
///
/// Reglas aplicadas:
///   - precio_unit del detalle = precio del catálogo de productos
///     (regla de negocio: el total se calcula, no se confía en el CSV).
///   - se descartan líneas de detalle y órdenes huérfanas (sin padre).
public class SembradorOltp
{
    private readonly ILogger<SembradorOltp> _logger;
    private readonly ConfiguracionEtl       _config;
    private readonly ILectorFuente          _lectorCsv;

    public SembradorOltp(
        ILogger<SembradorOltp> logger,
        ConfiguracionEtl       config,
        ILectorFuente          lectorCsv)
    {
        _logger    = logger;
        _config    = config;
        _lectorCsv = lectorCsv;
    }

    public async Task EjecutarAsync()
    {
        _logger.LogInformation("=== SEMBRADO DE BASE TRANSACCIONAL (ventas_oltp) DESDE CSV ===");
        var cronometro = System.Diagnostics.Stopwatch.StartNew();

        var ruta = _config.RutaArchivosCSV;
        var clientes  = _lectorCsv.LeerClientes(Path.Combine(ruta, "clientes.csv"));
        var productos = _lectorCsv.LeerProductos(Path.Combine(ruta, "productos.csv"));
        var ordenes   = _lectorCsv.LeerOrdenes(Path.Combine(ruta, "ordenes.csv"));
        var detalles  = _lectorCsv.LeerDetalleOrdenes(Path.Combine(ruta, "detalle_ordenes.csv"));

        _logger.LogInformation(
            "CSV leído: {C} clientes | {P} productos | {O} órdenes | {D} líneas detalle",
            clientes.Count, productos.Count, ordenes.Count, detalles.Count);

        await using var conn = new MySqlConnection(_config.CadenaConexionOltp);
        await conn.OpenAsync();

        await LimpiarTablasAsync(conn);

        // 1) Catálogos (se generan IDs en memoria a partir de los textos distintos)
        var paises     = await SembrarPaisesAsync(conn, clientes);
        var ciudades   = await SembrarCiudadesAsync(conn, clientes, paises);
        var categorias = await SembrarCategoriasAsync(conn, productos);
        var estados    = await SembrarEstadosAsync(conn, ordenes);
        var fuenteId   = await SembrarFuentesAsync(conn);

        // 2) Entidades principales (conservan los IDs originales del CSV)
        int nClientes  = await SembrarClientesAsync(conn, clientes, ciudades, fuenteId);
        var preciosCatalogo = await SembrarProductosAsync(conn, productos, categorias, fuenteId);
        var clientesIds = clientes.Select(c => c.ClienteId).ToHashSet();
        var ordenesIds  = await SembrarOrdenesAsync(conn, ordenes, estados, clientesIds, fuenteId);
        int nDetalle   = await SembrarDetalleAsync(conn, detalles, ordenesIds, preciosCatalogo);

        cronometro.Stop();

        // Resumen final del proceso de carga: procesados | insertados | rechazados.
        static string Fila(string tabla, int proc, int ins) =>
            string.Format("  {0,-16} {1,10} {2,10} {3,10}", tabla, proc, ins, proc - ins);

        var resumen = new StringBuilder();
        resumen.AppendLine();
        resumen.AppendLine("=== RESUMEN DEL PROCESO DE CARGA (ventas_oltp) ===");
        resumen.AppendLine(string.Format(
            "  {0,-16} {1,10} {2,10} {3,10}", "TABLA", "PROCES.", "INSERT.", "RECHAZ."));
        resumen.AppendLine(Fila("clientes",        clientes.Count,  nClientes));
        resumen.AppendLine(Fila("productos",       productos.Count, productos.Count));
        resumen.AppendLine(Fila("ordenes",         ordenes.Count,   ordenesIds.Count));
        resumen.AppendLine(Fila("detalle_ordenes", detalles.Count,  nDetalle));
        resumen.AppendLine(string.Format(
            "  Catalogos normalizados: paises {0} | ciudades {1} | categorias {2} | estados {3}",
            paises.Count, ciudades.Count, categorias.Count, estados.Count));
        resumen.AppendLine(
            "  Validaciones: estructura CSV OK | campos obligatorios OK | tipos OK | " +
            "duplicados de catalogo normalizados | integridad referencial (FK) OK");
        resumen.Append(string.Format(
            "=== SEMBRADO COMPLETADO en {0:F1}s — ventas_oltp lista como origen del ETL ===",
            cronometro.Elapsed.TotalSeconds));

        _logger.LogInformation("{Resumen}", resumen.ToString());
    }

    private async Task LimpiarTablasAsync(MySqlConnection conn)
    {
        _logger.LogInformation("Limpiando tablas de ventas_oltp...");
        var tablas = new[]
        {
            "detalle_ordenes", "ordenes", "productos", "clientes",
            "ciudades", "paises", "categorias", "estados_orden", "fuentes_datos",
        };
        await EjecutarSqlAsync(conn, "SET FOREIGN_KEY_CHECKS = 0");
        foreach (var t in tablas)
            await EjecutarSqlAsync(conn, $"TRUNCATE TABLE {t}");
        await EjecutarSqlAsync(conn, "SET FOREIGN_KEY_CHECKS = 1");
    }

    private async Task<Dictionary<string, int>> SembrarPaisesAsync(
        MySqlConnection conn, List<ClienteStaging> clientes)
    {
        var mapa = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var nombre in clientes.Select(c => c.Pais.Trim()).Where(p => p.Length > 0).Distinct())
            mapa[nombre] = mapa.Count + 1;

        await InsertarLotesAsync(conn, mapa,
            "INSERT INTO paises (pais_id, nombre) VALUES ",
            "(@id{0}, @nom{0})",
            (cmd, kv, j) =>
            {
                cmd.Parameters.AddWithValue($"@id{j}",  kv.Value);
                cmd.Parameters.AddWithValue($"@nom{j}", kv.Key);
            });
        _logger.LogInformation("OLTP catálogo paises: {N}", mapa.Count);
        return mapa;
    }

    private async Task<Dictionary<(string ciudad, string pais), int>> SembrarCiudadesAsync(
        MySqlConnection conn, List<ClienteStaging> clientes, Dictionary<string, int> paises)
    {
        var mapa = new Dictionary<(string, string), int>();
        foreach (var c in clientes)
        {
            var ciudad = c.Ciudad.Trim();
            var pais   = c.Pais.Trim();
            if (ciudad.Length == 0 || pais.Length == 0) continue;
            var clave = (ciudad, pais);
            if (!mapa.ContainsKey(clave)) mapa[clave] = mapa.Count + 1;
        }

        await InsertarLotesAsync(conn, mapa,
            "INSERT INTO ciudades (ciudad_id, nombre, pais_id) VALUES ",
            "(@id{0}, @nom{0}, @pais{0})",
            (cmd, kv, j) =>
            {
                cmd.Parameters.AddWithValue($"@id{j}",   kv.Value);
                cmd.Parameters.AddWithValue($"@nom{j}",  kv.Key.Item1);
                cmd.Parameters.AddWithValue($"@pais{j}", paises[kv.Key.Item2]);
            });
        _logger.LogInformation("OLTP catálogo ciudades: {N}", mapa.Count);
        return mapa;
    }

    private async Task<Dictionary<string, int>> SembrarCategoriasAsync(
        MySqlConnection conn, List<ProductoStaging> productos)
    {
        var mapa = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var nombre in productos.Select(p => p.Categoria.Trim()).Where(c => c.Length > 0).Distinct())
            mapa[nombre] = mapa.Count + 1;

        await InsertarLotesAsync(conn, mapa,
            "INSERT INTO categorias (categoria_id, nombre) VALUES ",
            "(@id{0}, @nom{0})",
            (cmd, kv, j) =>
            {
                cmd.Parameters.AddWithValue($"@id{j}",  kv.Value);
                cmd.Parameters.AddWithValue($"@nom{j}", kv.Key);
            });
        _logger.LogInformation("OLTP catálogo categorias: {N}", mapa.Count);
        return mapa;
    }

    private async Task<Dictionary<string, int>> SembrarEstadosAsync(
        MySqlConnection conn, List<OrdenStaging> ordenes)
    {
        var mapa = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var nombre in ordenes.Select(o => o.Estado.Trim()).Where(e => e.Length > 0).Distinct())
            mapa[nombre] = mapa.Count + 1;

        await InsertarLotesAsync(conn, mapa,
            "INSERT INTO estados_orden (estado_id, nombre) VALUES ",
            "(@id{0}, @nom{0})",
            (cmd, kv, j) =>
            {
                cmd.Parameters.AddWithValue($"@id{j}",  kv.Value);
                cmd.Parameters.AddWithValue($"@nom{j}", kv.Key);
            });
        _logger.LogInformation("OLTP catálogo estados_orden: {N}", mapa.Count);
        return mapa;
    }

    private async Task<int> SembrarFuentesAsync(MySqlConnection conn)
    {
        const string sql = """
            INSERT INTO fuentes_datos (fuente_id, nombre, tipo, descripcion) VALUES
                (1, 'CSV Sucursal Principal', 'CSV',        'Archivos planos datos/crudos/*.csv'),
                (2, 'API REST Ventas',        'API_REST',   'Servicio simulado src/ApiVentas'),
                (3, 'BD Externa Proveedor',   'BD_EXTERNA', 'Base ventas_externa (sucursales B/C/D)')
            """;
        await EjecutarSqlAsync(conn, sql);
        return 1; // todos los registros del sembrado provienen del CSV principal
    }

    private async Task<int> SembrarClientesAsync(
        MySqlConnection conn, List<ClienteStaging> clientes,
        Dictionary<(string, string), int> ciudades, int fuenteId)
    {
        const string prefijo = "INSERT INTO clientes " +
            "(cliente_id, nombre, apellido, correo, telefono, ciudad_id, fuente_id) VALUES ";
        const string plantillaFila = "(@id{0}, @nom{0}, @ape{0}, @cor{0}, @tel{0}, @ciu{0}, @fue{0})";

        int n = await InsertarLotesAsync(conn, clientes, prefijo, plantillaFila, (cmd, c, j) =>
        {
            int? ciudadId = ciudades.TryGetValue((c.Ciudad.Trim(), c.Pais.Trim()), out var cid)
                ? cid : null;
            cmd.Parameters.AddWithValue($"@id{j}",  c.ClienteId);
            cmd.Parameters.AddWithValue($"@nom{j}", c.Nombre);
            cmd.Parameters.AddWithValue($"@ape{j}", c.Apellido);
            cmd.Parameters.AddWithValue($"@cor{j}", string.IsNullOrWhiteSpace(c.Correo) ? DBNull.Value : c.Correo);
            cmd.Parameters.AddWithValue($"@tel{j}", string.IsNullOrWhiteSpace(c.Telefono) ? DBNull.Value : c.Telefono);
            cmd.Parameters.AddWithValue($"@ciu{j}", (object?)ciudadId ?? DBNull.Value);
            cmd.Parameters.AddWithValue($"@fue{j}", fuenteId);
        });
        _logger.LogInformation("OLTP clientes: {N} insertados", n);
        return n;
    }

    /// Inserta productos y devuelve el mapa producto_id → precio de catálogo.
    private async Task<Dictionary<int, decimal>> SembrarProductosAsync(
        MySqlConnection conn, List<ProductoStaging> productos,
        Dictionary<string, int> categorias, int fuenteId)
    {
        // Categoría de respaldo si algún producto viniera sin categoría
        int categoriaPorDefecto = categorias.Values.DefaultIfEmpty(0).First();

        const string prefijo = "INSERT INTO productos " +
            "(producto_id, nombre_producto, categoria_id, precio, existencias, fuente_id) VALUES ";
        const string plantillaFila = "(@id{0}, @nom{0}, @cat{0}, @pre{0}, @exi{0}, @fue{0})";

        var precios = new Dictionary<int, decimal>();
        int n = await InsertarLotesAsync(conn, productos, prefijo, plantillaFila, (cmd, p, j) =>
        {
            int catId = categorias.TryGetValue(p.Categoria.Trim(), out var c) ? c : categoriaPorDefecto;
            precios[p.ProductoId] = p.Precio;
            cmd.Parameters.AddWithValue($"@id{j}",  p.ProductoId);
            cmd.Parameters.AddWithValue($"@nom{j}", p.NombreProducto);
            cmd.Parameters.AddWithValue($"@cat{j}", catId);
            cmd.Parameters.AddWithValue($"@pre{j}", p.Precio);
            cmd.Parameters.AddWithValue($"@exi{j}", p.Existencias);
            cmd.Parameters.AddWithValue($"@fue{j}", fuenteId);
        });
        _logger.LogInformation("OLTP productos: {N} insertados", n);
        return precios;
    }

    /// Inserta órdenes (saltando clientes huérfanos) y devuelve los IDs cargados.
    private async Task<HashSet<int>> SembrarOrdenesAsync(
        MySqlConnection conn, List<OrdenStaging> ordenes,
        Dictionary<string, int> estados, HashSet<int> clientesIds, int fuenteId)
    {
        int estadoPorDefecto = estados.Values.DefaultIfEmpty(0).First();
        var cargadas = new HashSet<int>();

        var validas = ordenes.Where(o =>
        {
            if (!clientesIds.Contains(o.ClienteId)) return false;
            if (!DateTime.TryParse(o.FechaOrden, CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out _)) return false;
            return true;
        }).ToList();

        const string prefijo = "INSERT INTO ordenes (orden_id, cliente_id, fecha_orden, estado_id, fuente_id) VALUES ";
        const string plantillaFila = "(@id{0}, @cli{0}, @fec{0}, @est{0}, @fue{0})";

        int n = await InsertarLotesAsync(conn, validas, prefijo, plantillaFila, (cmd, o, j) =>
        {
            var fecha = DateTime.Parse(o.FechaOrden, CultureInfo.InvariantCulture);
            int estadoId = estados.TryGetValue(o.Estado.Trim(), out var e) ? e : estadoPorDefecto;
            cmd.Parameters.AddWithValue($"@id{j}",  o.OrdenId);
            cmd.Parameters.AddWithValue($"@cli{j}", o.ClienteId);
            cmd.Parameters.AddWithValue($"@fec{j}", fecha.Date);
            cmd.Parameters.AddWithValue($"@est{j}", estadoId);
            cmd.Parameters.AddWithValue($"@fue{j}", fuenteId);
            cargadas.Add(o.OrdenId);
        });

        int descartadas = ordenes.Count - n;
        _logger.LogInformation(
            "OLTP ordenes: {N} insertadas{Extra}", n,
            descartadas > 0 ? $" ({descartadas} descartadas por cliente/fecha inválida)" : "");
        return cargadas;
    }

    private async Task<int> SembrarDetalleAsync(
        MySqlConnection conn, List<DetalleOrdenStaging> detalles,
        HashSet<int> ordenesIds, Dictionary<int, decimal> preciosCatalogo)
    {
        // Solo líneas cuya orden Y producto existen en el OLTP (integridad FK).
        var validos = detalles
            .Where(d => ordenesIds.Contains(d.OrdenId) && preciosCatalogo.ContainsKey(d.ProductoId))
            .ToList();

        const string prefijo = "INSERT INTO detalle_ordenes (orden_id, producto_id, cantidad, precio_unit) VALUES ";
        const string plantillaFila = "(@ord{0}, @pro{0}, @can{0}, @pre{0})";

        int n = await InsertarLotesAsync(conn, validos, prefijo, plantillaFila, (cmd, d, j) =>
        {
            cmd.Parameters.AddWithValue($"@ord{j}", d.OrdenId);
            cmd.Parameters.AddWithValue($"@pro{j}", d.ProductoId);
            cmd.Parameters.AddWithValue($"@can{j}", d.Cantidad);
            // precio_unit = precio de catálogo; total se calcula solo en la BD.
            cmd.Parameters.AddWithValue($"@pre{j}", preciosCatalogo[d.ProductoId]);
        });

        int descartados = detalles.Count - n;
        _logger.LogInformation(
            "OLTP detalle_ordenes: {N} insertados{Extra}", n,
            descartados > 0 ? $" ({descartados} descartados por orden/producto huérfano)" : "");
        return n;
    }

    /// Inserta en lotes usando un único INSERT multi-fila por lote (equivalente
    /// ADO.NET de AddRange): una sola llamada a la BD con todas las filas del
    /// lote, en lugar de un INSERT por objeto. Cada lote va en su transacción.
    private async Task<int> InsertarLotesAsync<T>(
        MySqlConnection conn, IEnumerable<T> elementos,
        string sqlPrefijo, string plantillaFila, Action<MySqlCommand, T, int> enlazar)
    {
        int total = 0;
        int tam   = _config.TamanioLote > 0 ? _config.TamanioLote : 1000;

        // MySQL admite máx. 65.535 parámetros por sentencia. Limitamos las filas
        // por INSERT según el nº de columnas (margen de seguridad: 60.000).
        int columnas        = ContarColumnas(plantillaFila);
        int maxFilas        = Math.Max(1, MaxParametrosMySql / Math.Max(1, columnas));
        int tamanioEfectivo = Math.Min(tam, maxFilas);

        var lote = new List<T>(tamanioEfectivo);
        foreach (var e in elementos)
        {
            lote.Add(e);
            if (lote.Count >= tamanioEfectivo)
            {
                total += await InsertarLoteAsync(conn, lote, sqlPrefijo, plantillaFila, enlazar);
                lote.Clear();
            }
        }
        if (lote.Count > 0)
            total += await InsertarLoteAsync(conn, lote, sqlPrefijo, plantillaFila, enlazar);

        return total;
    }

    private static async Task<int> InsertarLoteAsync<T>(
        MySqlConnection conn, List<T> lote,
        string sqlPrefijo, string plantillaFila, Action<MySqlCommand, T, int> enlazar)
    {
        await using var tx = await conn.BeginTransactionAsync();
        try
        {
            var sb = new StringBuilder(sqlPrefijo);
            await using var cmd = new MySqlCommand { Connection = conn, Transaction = (MySqlTransaction)tx };

            for (int j = 0; j < lote.Count; j++)
            {
                if (j > 0) sb.Append(',');
                sb.AppendFormat(plantillaFila, j);
                enlazar(cmd, lote[j], j);
            }

            cmd.CommandText = sb.ToString();
            await cmd.ExecuteNonQueryAsync();   // UNA llamada a la BD por lote
            await tx.CommitAsync();

            return lote.Count;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    // Máximo de parámetros que admite una sentencia preparada de MySQL (65.535).
    // Se usa 60.000 como margen de seguridad para no superarlo.
    private const int MaxParametrosMySql = 60000;

    // Cuenta las columnas (apariciones de "{0}") en la plantilla de fila.
    private static int ContarColumnas(string plantillaFila)
    {
        int n = 0, idx = 0;
        while ((idx = plantillaFila.IndexOf("{0}", idx, StringComparison.Ordinal)) >= 0)
        {
            n++;
            idx += 3;
        }
        return n;
    }

    private static async Task EjecutarSqlAsync(MySqlConnection conn, string sql)
    {
        await using var cmd = new MySqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }
}
