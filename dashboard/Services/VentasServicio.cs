using Dashboard.Models;
using MySql.Data.MySqlClient;

namespace Dashboard.Services;

public class VentasServicio
{
    private readonly string                  _conexion;
    private readonly ILogger<VentasServicio> _logger;

    public VentasServicio(IConfiguration config, ILogger<VentasServicio> logger)
    {
        _logger   = logger;
        _conexion = config.GetConnectionString("Analitico")
            ?? throw new InvalidOperationException("Falta la cadena de conexión 'Analitico' en appsettings.json.");
    }

    public async Task<VentasViewModel> ObtenerDashboardAsync()
    {
        var vm = new VentasViewModel();
        try
        {
            await using var conn = new MySqlConnection(_conexion);
            await conn.OpenAsync();

            vm.Resumen          = await ObtenerResumenAsync(conn);
            vm.PorCategoria     = await ObtenerPorCategoriaAsync(conn);
            vm.PorMes           = await ObtenerPorMesAsync(conn);
            vm.TopProductos     = await ObtenerTopProductosAsync(conn);
            vm.PorEstado        = await ObtenerPorEstadoAsync(conn);
            vm.ParticipacionCat = await ObtenerParticipacionCategoriaAsync(conn);
            vm.Crecimiento      = await ObtenerCrecimientoAsync(conn);
            vm.PorCiudad        = await ObtenerPorCiudadAsync(conn);
            vm.PorTrimestre     = await ObtenerPorTrimestreAsync(conn);
            vm.FechaCarga       = DateTime.Now;
        }
        catch (MySqlException ex)
        {
            _logger.LogError(ex, "Error de MySQL al cargar el dashboard");
            vm.TieneError   = true;
            vm.MensajeError = ex.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inesperado al cargar el dashboard");
            vm.TieneError   = true;
            vm.MensajeError = "Error inesperado al conectar con la base de datos.";
        }
        return vm;
    }

    private static async Task<ResumenGeneral> ObtenerResumenAsync(MySqlConnection conn)
    {
        const string sql = "SELECT * FROM vw_resumen_general";
        await using var cmd = new MySqlCommand(sql, conn);
        await using var r   = (MySqlDataReader)await cmd.ExecuteReaderAsync();
        if (!await r.ReadAsync()) return new();

        return new ResumenGeneral
        {
            TotalOrdenes      = Val<int>(r["total_ordenes"]),
            ClientesActivos   = Val<int>(r["clientes_activos"]),
            ProductosVendidos = Val<int>(r["productos_vendidos"]),
            IngresosTotal     = Val<decimal>(r["ingresos_totales"]),
            TicketPromedio    = Val<decimal>(r["valor_promedio_linea"]),
            PrimerVenta       = FechaStr(r["primer_venta"]),
            UltimaVenta       = FechaStr(r["ultima_venta"]),
        };
    }

    private static string FechaStr(object v)
        => v == DBNull.Value ? "" : Convert.ToDateTime(v).ToString("yyyy-MM-dd");

    private static T Val<T>(object value) where T : struct
        => value == DBNull.Value ? default : (T)Convert.ChangeType(value, typeof(T));

    private static async Task<List<VentaCategoria>> ObtenerPorCategoriaAsync(MySqlConnection conn)
    {
        const string sql = """
            SELECT categoria, ingresos_totales, unidades_vendidas
            FROM vw_ventas_por_categoria
            ORDER BY ingresos_totales DESC
            """;
        return await LeerListaAsync(conn, sql, r => new VentaCategoria
        {
            Categoria        = r["categoria"].ToString() ?? "",
            IngresosTotal    = Val<decimal>(r["ingresos_totales"]),
            UnidadesVendidas = Val<int>(r["unidades_vendidas"]),
        });
    }

    private static async Task<List<VentaMes>> ObtenerPorMesAsync(MySqlConnection conn)
    {
        const string sql = """
            SELECT periodo, ingresos_totales, total_ordenes
            FROM vw_ventas_por_mes
            ORDER BY periodo
            """;
        return await LeerListaAsync(conn, sql, r => new VentaMes
        {
            Periodo       = r["periodo"].ToString() ?? "",
            IngresosTotal = Val<decimal>(r["ingresos_totales"]),
            TotalOrdenes  = Val<int>(r["total_ordenes"]),
        });
    }

    private static async Task<List<TopProducto>> ObtenerTopProductosAsync(MySqlConnection conn)
    {
        const string sql = """
            SELECT nombre_producto, categoria, unidades_vendidas, ingresos_totales
            FROM vw_top_productos
            """;
        return await LeerListaAsync(conn, sql, r => new TopProducto
        {
            NombreProducto   = r["nombre_producto"].ToString() ?? "",
            Categoria        = r["categoria"].ToString() ?? "",
            UnidadesVendidas = Val<int>(r["unidades_vendidas"]),
            IngresosTotal    = Val<decimal>(r["ingresos_totales"]),
        });
    }

    private static async Task<List<OrdenEstado>> ObtenerPorEstadoAsync(MySqlConnection conn)
    {
        const string sql = """
            SELECT estado, cantidad_ordenes, porcentaje
            FROM vw_ordenes_por_estado
            ORDER BY cantidad_ordenes DESC
            """;
        return await LeerListaAsync(conn, sql, r => new OrdenEstado
        {
            Estado     = r["estado"].ToString() ?? "",
            Cantidad   = Val<int>(r["cantidad_ordenes"]),
            Porcentaje = Val<decimal>(r["porcentaje"]),
        });
    }

    private static async Task<List<CategoriaParticipacion>> ObtenerParticipacionCategoriaAsync(MySqlConnection conn)
    {
        const string sql = """
            SELECT categoria, porcentaje_del_total
            FROM vw_categoria_participacion
            ORDER BY porcentaje_del_total DESC
            """;
        return await LeerListaAsync(conn, sql, r => new CategoriaParticipacion
        {
            Categoria  = r["categoria"].ToString() ?? "",
            Porcentaje = Val<decimal>(r["porcentaje_del_total"]),
        });
    }

    private static async Task<List<CrecimientoMes>> ObtenerCrecimientoAsync(MySqlConnection conn)
    {
        // El primer mes no tiene mes anterior (crecimiento_pct NULL): se omite.
        const string sql = """
            SELECT periodo, crecimiento_pct
            FROM vw_crecimiento_mensual
            WHERE crecimiento_pct IS NOT NULL
            ORDER BY anio, mes
            """;
        return await LeerListaAsync(conn, sql, r => new CrecimientoMes
        {
            Periodo        = r["periodo"].ToString() ?? "",
            CrecimientoPct = Val<decimal>(r["crecimiento_pct"]),
        });
    }

    private static async Task<List<VentaCiudad>> ObtenerPorCiudadAsync(MySqlConnection conn)
    {
        const string sql = """
            SELECT ciudad, pais, ingresos_totales
            FROM vw_ventas_por_ciudad
            ORDER BY ingresos_totales DESC
            LIMIT 10
            """;
        return await LeerListaAsync(conn, sql, r => new VentaCiudad
        {
            Ciudad        = r["ciudad"].ToString() ?? "",
            Pais          = r["pais"].ToString() ?? "",
            IngresosTotal = Val<decimal>(r["ingresos_totales"]),
        });
    }

    private static async Task<List<VentaTrimestre>> ObtenerPorTrimestreAsync(MySqlConnection conn)
    {
        const string sql = """
            SELECT periodo, ingresos_totales
            FROM vw_ventas_por_trimestre
            ORDER BY anio, trimestre
            """;
        return await LeerListaAsync(conn, sql, r => new VentaTrimestre
        {
            Periodo       = r["periodo"].ToString() ?? "",
            IngresosTotal = Val<decimal>(r["ingresos_totales"]),
        });
    }

    private static async Task<List<T>> LeerListaAsync<T>(
        MySqlConnection conn, string sql, Func<System.Data.Common.DbDataReader, T> mapear)
    {
        var lista = new List<T>();
        await using var cmd = new MySqlCommand(sql, conn);
        await using var r   = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
            lista.Add(mapear(r));
        return lista;
    }
}
