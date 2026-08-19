using System.Text;
using EtlServicio.Configuracion;
using EtlServicio.Modelos.Staging;
using Microsoft.Extensions.Logging;
using MySql.Data.MySqlClient;

namespace EtlServicio.Servicios;

public class CargadorStaging
{
    private readonly ILogger<CargadorStaging> _logger;
    private readonly string _conexion;
    private readonly int    _tamanioLote;

    public CargadorStaging(ILogger<CargadorStaging> logger, ConfiguracionEtl config)
    {
        _logger      = logger;
        _conexion    = config.CadenaConexionStaging;
        _tamanioLote = config.TamanioLote;
    }

    // Constructor para pruebas de rendimiento con bases separadas
    public CargadorStaging(ILogger<CargadorStaging> logger, string conexion, int tamanioLote)
    {
        _logger      = logger;
        _conexion    = conexion;
        _tamanioLote = tamanioLote;
    }

    public async Task LimpiarStagingAsync()
    {
        _logger.LogInformation("Limpiando tablas de staging...");
        await using var conn = new MySqlConnection(_conexion);
        await conn.OpenAsync();
        var tablas = new[] { "stg_detalle_ordenes", "stg_ordenes", "stg_clientes", "stg_productos" };
        foreach (var tabla in tablas)
        {
            var cmd = new MySqlCommand($"TRUNCATE TABLE {tabla}", conn);
            await cmd.ExecuteNonQueryAsync();
        }
        _logger.LogInformation("Staging limpiado correctamente.");
    }

    public async Task<int> CargarClientesAsync(IEnumerable<ClienteStaging> registros)
    {
        const string prefijo = @"INSERT INTO stg_clientes
            (cliente_id, nombre, apellido, correo, telefono, ciudad, pais, estado_carga, error_detalle) VALUES ";
        const string plantillaFila = "(@cid{0}, @nom{0}, @ape{0}, @cor{0}, @tel{0}, @ciu{0}, @pai{0}, @est{0}, @err{0})";

        return await CargarEnLotesAsync(registros, prefijo, plantillaFila, (cmd, r, j) =>
        {
            cmd.Parameters.AddWithValue($"@cid{j}", r.ClienteId);
            cmd.Parameters.AddWithValue($"@nom{j}", r.Nombre);
            cmd.Parameters.AddWithValue($"@ape{j}", r.Apellido);
            cmd.Parameters.AddWithValue($"@cor{j}", r.Correo);
            cmd.Parameters.AddWithValue($"@tel{j}", r.Telefono);
            cmd.Parameters.AddWithValue($"@ciu{j}", r.Ciudad);
            cmd.Parameters.AddWithValue($"@pai{j}", r.Pais);
            cmd.Parameters.AddWithValue($"@est{j}", r.EstadoCarga);
            cmd.Parameters.AddWithValue($"@err{j}", (object?)r.ErrorDetalle ?? DBNull.Value);
        }, "clientes");
    }

    public async Task<int> CargarProductosAsync(IEnumerable<ProductoStaging> registros)
    {
        const string prefijo = @"INSERT INTO stg_productos
            (producto_id, nombre_producto, categoria, precio, existencias, estado_carga, error_detalle) VALUES ";
        const string plantillaFila = "(@pid{0}, @nom{0}, @cat{0}, @pre{0}, @exi{0}, @est{0}, @err{0})";

        return await CargarEnLotesAsync(registros, prefijo, plantillaFila, (cmd, r, j) =>
        {
            cmd.Parameters.AddWithValue($"@pid{j}", r.ProductoId);
            cmd.Parameters.AddWithValue($"@nom{j}", r.NombreProducto);
            cmd.Parameters.AddWithValue($"@cat{j}", r.Categoria);
            cmd.Parameters.AddWithValue($"@pre{j}", r.Precio);
            cmd.Parameters.AddWithValue($"@exi{j}", r.Existencias);
            cmd.Parameters.AddWithValue($"@est{j}", r.EstadoCarga);
            cmd.Parameters.AddWithValue($"@err{j}", (object?)r.ErrorDetalle ?? DBNull.Value);
        }, "productos");
    }

    public async Task<int> CargarOrdenesAsync(IEnumerable<OrdenStaging> registros)
    {
        const string prefijo = @"INSERT INTO stg_ordenes
            (orden_id, cliente_id, fecha_orden, estado, estado_carga, error_detalle) VALUES ";
        const string plantillaFila = "(@oid{0}, @cid{0}, @fec{0}, @est{0}, @ecg{0}, @err{0})";

        return await CargarEnLotesAsync(registros, prefijo, plantillaFila, (cmd, r, j) =>
        {
            cmd.Parameters.AddWithValue($"@oid{j}", r.OrdenId);
            cmd.Parameters.AddWithValue($"@cid{j}", r.ClienteId);
            cmd.Parameters.AddWithValue($"@fec{j}", r.FechaOrden);
            cmd.Parameters.AddWithValue($"@est{j}", r.Estado);
            cmd.Parameters.AddWithValue($"@ecg{j}", r.EstadoCarga);
            cmd.Parameters.AddWithValue($"@err{j}", (object?)r.ErrorDetalle ?? DBNull.Value);
        }, "ordenes");
    }

    public async Task<int> CargarDetalleOrdenesAsync(IEnumerable<DetalleOrdenStaging> registros)
    {
        const string prefijo = @"INSERT INTO stg_detalle_ordenes
            (orden_id, producto_id, cantidad, precio_total_csv, estado_carga, error_detalle) VALUES ";
        const string plantillaFila = "(@oid{0}, @pid{0}, @can{0}, @ptc{0}, @est{0}, @err{0})";

        return await CargarEnLotesAsync(registros, prefijo, plantillaFila, (cmd, r, j) =>
        {
            cmd.Parameters.AddWithValue($"@oid{j}", r.OrdenId);
            cmd.Parameters.AddWithValue($"@pid{j}", r.ProductoId);
            cmd.Parameters.AddWithValue($"@can{j}", r.Cantidad);
            cmd.Parameters.AddWithValue($"@ptc{j}", r.PrecioTotalCsv);
            cmd.Parameters.AddWithValue($"@est{j}", r.EstadoCarga);
            cmd.Parameters.AddWithValue($"@err{j}", (object?)r.ErrorDetalle ?? DBNull.Value);
        }, "detalle_ordenes");
    }

    /// Carga por lotes usando un único INSERT multi-fila por lote (equivalente
    /// ADO.NET de AddRange): una sola llamada a la BD con todas las filas del
    /// lote, en lugar de un INSERT por objeto. Cada lote va en su transacción.
    private async Task<int> CargarEnLotesAsync<T>(
        IEnumerable<T> registros,
        string sqlPrefijo,
        string plantillaFila,
        Action<MySqlCommand, T, int> enlazar,
        string nombreTabla)
    {
        int total = 0;
        await using var conn = new MySqlConnection(_conexion);
        await conn.OpenAsync();

        // MySQL admite máx. 65.535 parámetros por sentencia. Limitamos las filas
        // por INSERT según el nº de columnas (margen de seguridad: 60.000).
        int columnas        = ContarColumnas(plantillaFila);
        int maxFilas        = Math.Max(1, MaxParametrosMySql / Math.Max(1, columnas));
        int tamanioEfectivo = Math.Min(_tamanioLote, maxFilas);

        var lote = new List<T>(tamanioEfectivo);
        foreach (var r in registros)
        {
            lote.Add(r);
            if (lote.Count >= tamanioEfectivo)
            {
                total += await InsertarLoteAsync(conn, lote, sqlPrefijo, plantillaFila, enlazar);
                lote.Clear();
            }
        }
        if (lote.Count > 0)
            total += await InsertarLoteAsync(conn, lote, sqlPrefijo, plantillaFila, enlazar);

        _logger.LogInformation("Staging {Tabla}: {Total} registros insertados", nombreTabla, total);
        return total;
    }

    private static async Task<int> InsertarLoteAsync<T>(
        MySqlConnection conn,
        List<T> lote,
        string sqlPrefijo,
        string plantillaFila,
        Action<MySqlCommand, T, int> enlazar)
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
}
