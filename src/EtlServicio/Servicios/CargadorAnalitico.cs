using System.Text;
using EtlServicio.Configuracion;
using EtlServicio.Modelos.Analitico;
using Microsoft.Extensions.Logging;
using MySql.Data.MySqlClient;

namespace EtlServicio.Servicios;

public class CargadorAnalitico
{
    private readonly ILogger<CargadorAnalitico> _logger;
    private readonly string _conexion;
    private readonly int    _tamanioLote;

    public CargadorAnalitico(ILogger<CargadorAnalitico> logger, ConfiguracionEtl config)
    {
        _logger      = logger;
        _conexion    = config.CadenaConexionAnalitico;
        _tamanioLote = config.TamanioLote;
    }

    // Constructor para pruebas de rendimiento con bases separadas
    public CargadorAnalitico(ILogger<CargadorAnalitico> logger, string conexion, int tamanioLote)
    {
        _logger      = logger;
        _conexion    = conexion;
        _tamanioLote = tamanioLote;
    }

    public async Task LimpiarAnaliticoAsync()
    {
        _logger.LogInformation("Limpiando tablas analíticas...");
        await using var conn = new MySqlConnection(_conexion);
        await conn.OpenAsync();

        // Desactivar FK temporalmente para TRUNCATE
        await EjecutarAsync(conn, "SET FOREIGN_KEY_CHECKS = 0");
        foreach (var t in new[] { "fact_detalle_ordenes", "fact_ordenes", "dim_tiempo", "dim_clientes", "dim_productos" })
            await EjecutarAsync(conn, $"TRUNCATE TABLE {t}");
        await EjecutarAsync(conn, "SET FOREIGN_KEY_CHECKS = 1");
    }

    public async Task<int> CargarClientesAsync(List<Cliente> clientes)
    {
        const string prefijo = @"INSERT IGNORE INTO dim_clientes
            (cliente_id, nombre, apellido, correo, telefono, ciudad, pais) VALUES ";
        const string plantillaFila = "(@cid{0}, @nom{0}, @ape{0}, @cor{0}, @tel{0}, @ciu{0}, @pai{0})";

        return await InsertarEnLotesAsync(clientes, prefijo, plantillaFila, (cmd, c, j) =>
        {
            cmd.Parameters.AddWithValue($"@cid{j}", c.ClienteId);
            cmd.Parameters.AddWithValue($"@nom{j}", c.Nombre);
            cmd.Parameters.AddWithValue($"@ape{j}", c.Apellido);
            cmd.Parameters.AddWithValue($"@cor{j}", c.Correo);
            cmd.Parameters.AddWithValue($"@tel{j}", c.Telefono);
            cmd.Parameters.AddWithValue($"@ciu{j}", c.Ciudad);
            cmd.Parameters.AddWithValue($"@pai{j}", c.Pais);
        }, "dim_clientes");
    }

    public async Task<int> CargarProductosAsync(List<Producto> productos)
    {
        const string prefijo = @"INSERT IGNORE INTO dim_productos
            (producto_id, nombre_producto, categoria, precio, existencias) VALUES ";
        const string plantillaFila = "(@pid{0}, @nom{0}, @cat{0}, @pre{0}, @exi{0})";

        return await InsertarEnLotesAsync(productos, prefijo, plantillaFila, (cmd, p, j) =>
        {
            cmd.Parameters.AddWithValue($"@pid{j}", p.ProductoId);
            cmd.Parameters.AddWithValue($"@nom{j}", p.NombreProducto);
            cmd.Parameters.AddWithValue($"@cat{j}", p.Categoria);
            cmd.Parameters.AddWithValue($"@pre{j}", p.Precio);
            cmd.Parameters.AddWithValue($"@exi{j}", p.Existencias);
        }, "dim_productos");
    }

    /// Carga la dimensión tiempo con una fila por cada fecha distinta presente
    /// en las órdenes. Debe ejecutarse ANTES de CargarOrdenesAsync porque
    /// fact_ordenes.fecha_id tiene FK hacia dim_tiempo.
    public async Task<int> CargarTiempoAsync(List<Orden> ordenes)
    {
        var dias = ordenes
            .Select(o => o.FechaOrden.Date)
            .Distinct()
            .Select(DimTiempo.DesdeFecha)
            .ToList();

        const string prefijo = @"INSERT IGNORE INTO dim_tiempo
            (fecha_id, fecha, anio, trimestre, mes, nombre_mes, dia, dia_semana, nombre_dia) VALUES ";
        const string plantillaFila =
            "(@fid{0}, @fec{0}, @ani{0}, @tri{0}, @mes{0}, @nme{0}, @dia{0}, @dse{0}, @nds{0})";

        return await InsertarEnLotesAsync(dias, prefijo, plantillaFila, (cmd, t, j) =>
        {
            cmd.Parameters.AddWithValue($"@fid{j}", t.FechaId);
            cmd.Parameters.AddWithValue($"@fec{j}", t.Fecha.ToString("yyyy-MM-dd"));
            cmd.Parameters.AddWithValue($"@ani{j}", t.Anio);
            cmd.Parameters.AddWithValue($"@tri{j}", t.Trimestre);
            cmd.Parameters.AddWithValue($"@mes{j}", t.Mes);
            cmd.Parameters.AddWithValue($"@nme{j}", t.NombreMes);
            cmd.Parameters.AddWithValue($"@dia{j}", t.Dia);
            cmd.Parameters.AddWithValue($"@dse{j}", t.DiaSemana);
            cmd.Parameters.AddWithValue($"@nds{j}", t.NombreDia);
        }, "dim_tiempo");
    }

    public async Task<int> CargarOrdenesAsync(List<Orden> ordenes)
    {
        const string prefijo = @"INSERT IGNORE INTO fact_ordenes
            (orden_id, cliente_id, fecha_id, fecha_orden, estado) VALUES ";
        const string plantillaFila = "(@oid{0}, @cid{0}, @fid{0}, @fec{0}, @est{0})";

        return await InsertarEnLotesAsync(ordenes, prefijo, plantillaFila, (cmd, o, j) =>
        {
            cmd.Parameters.AddWithValue($"@oid{j}", o.OrdenId);
            cmd.Parameters.AddWithValue($"@cid{j}", o.ClienteId);
            cmd.Parameters.AddWithValue($"@fid{j}", o.FechaId);
            cmd.Parameters.AddWithValue($"@fec{j}", o.FechaOrden.ToString("yyyy-MM-dd"));
            cmd.Parameters.AddWithValue($"@est{j}", o.Estado);
        }, "fact_ordenes");
    }

    public async Task<int> CargarDetalleOrdenesAsync(List<DetalleOrden> detalles)
    {
        // No se inserta 'total': es una columna generada (STORED) que la BD
        // calcula como cantidad * precio_unit. Insertarla daría error en MySQL.
        const string prefijo = @"INSERT INTO fact_detalle_ordenes
            (orden_id, producto_id, cantidad, precio_unit) VALUES ";
        const string plantillaFila = "(@oid{0}, @pid{0}, @can{0}, @pru{0})";

        return await InsertarEnLotesAsync(detalles, prefijo, plantillaFila, (cmd, d, j) =>
        {
            cmd.Parameters.AddWithValue($"@oid{j}", d.OrdenId);
            cmd.Parameters.AddWithValue($"@pid{j}", d.ProductoId);
            cmd.Parameters.AddWithValue($"@can{j}", d.Cantidad);
            cmd.Parameters.AddWithValue($"@pru{j}", d.PrecioUnit);
        }, "fact_detalle_ordenes");
    }

    /// Inserta en lotes usando un único INSERT multi-fila por lote (equivalente
    /// ADO.NET de AddRange): en vez de N llamadas a la BD —una por objeto— se
    /// ejecuta UNA sola sentencia con todas las filas del lote. Cada lote va en
    /// su propia transacción.
    private async Task<int> InsertarEnLotesAsync<T>(
        List<T> registros,
        string sqlPrefijo,
        string plantillaFila,
        Action<MySqlCommand, T, int> enlazar,
        string nombreTabla)
    {
        int total = 0;
        await using var conn = new MySqlConnection(_conexion);
        await conn.OpenAsync();

        // MySQL admite máx. 65.535 parámetros por sentencia. Limitamos las filas
        // por INSERT según el nº de columnas para no superarlo aunque TamanioLote
        // sea muy grande (margen de seguridad: 60.000).
        int columnas          = ContarColumnas(plantillaFila);
        int maxFilasSentencia = Math.Max(1, MaxParametrosMySql / Math.Max(1, columnas));
        int tamanioEfectivo   = Math.Min(_tamanioLote, maxFilasSentencia);

        for (int i = 0; i < registros.Count; i += tamanioEfectivo)
        {
            var lote = registros.Skip(i).Take(tamanioEfectivo).ToList();
            await using var tx = await conn.BeginTransactionAsync();
            try
            {
                // Construir un solo INSERT con todas las tuplas del lote.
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

                total += lote.Count;
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }

        _logger.LogInformation("Analítico {Tabla}: {Total} registros insertados", nombreTabla, total);
        return total;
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

    private static async Task EjecutarAsync(MySqlConnection conn, string sql)
    {
        await using var cmd = new MySqlCommand(sql, conn);
        await cmd.ExecuteNonQueryAsync();
    }
}
