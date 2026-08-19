using Dashboard.Models;
using MySql.Data.MySqlClient;

namespace Dashboard.Services;

public class ClientesServicio
{
    private readonly string                   _conexion;
    private readonly ILogger<ClientesServicio> _logger;

    public ClientesServicio(IConfiguration config, ILogger<ClientesServicio> logger)
    {
        _logger   = logger;
        _conexion = config.GetConnectionString("Analitico")
            ?? throw new InvalidOperationException("Falta la cadena de conexión 'Analitico' en appsettings.json.");
    }

    public async Task<ClientesViewModel> ObtenerClientesAsync()
    {
        var vm = new ClientesViewModel();
        try
        {
            await using var conn = new MySqlConnection(_conexion);
            await conn.OpenAsync();

            // Todos los clientes con sus ventas confirmadas (Shipped + Delivered)
            const string sql = """
                SELECT
                    c.cliente_id,
                    c.nombre_completo,
                    c.correo,
                    c.ciudad,
                    c.pais,
                    COUNT(DISTINCT v.orden_id)           AS total_ordenes,
                    COALESCE(SUM(v.cantidad), 0)         AS unidades_compradas,
                    COALESCE(ROUND(SUM(v.total), 2), 0)  AS ingresos_generados
                FROM dim_clientes c
                LEFT JOIN vw_detalle_ventas_validas v ON v.cliente_id = c.cliente_id
                GROUP BY c.cliente_id, c.nombre_completo, c.correo, c.ciudad, c.pais
                ORDER BY ingresos_generados DESC
                """;

            await using var cmd = new MySqlCommand(sql, conn);
            await using (var r = (MySqlDataReader)await cmd.ExecuteReaderAsync())
            {
                while (await r.ReadAsync())
                {
                    vm.Clientes.Add(new ClienteItemViewModel
                    {
                        ClienteId         = r.GetInt32("cliente_id"),
                        NombreCompleto    = r.GetString("nombre_completo"),
                        Correo            = r.GetString("correo"),
                        Ciudad            = r.GetString("ciudad"),
                        Pais              = r.GetString("pais"),
                        TotalOrdenes      = r.GetInt32("total_ordenes"),
                        UnidadesCompradas = Convert.ToInt32(r["unidades_compradas"]),
                        IngresosGenerados = r.GetDecimal("ingresos_generados"),
                    });
                }
            }

            // % del total que concentra el Top 5 de clientes (vista dedicada)
            await using (var cmdTop5 = new MySqlCommand("SELECT porcentaje_top5 FROM vw_participacion_top5_clientes", conn))
            await using (var rt = (MySqlDataReader)await cmdTop5.ExecuteReaderAsync())
            {
                if (await rt.ReadAsync() && rt["porcentaje_top5"] != DBNull.Value)
                    vm.PorcentajeTop5 = Convert.ToDecimal(rt["porcentaje_top5"]);
            }

            vm.TotalClientes   = vm.Clientes.Count;
            vm.ClientesActivos = vm.Clientes.Count(c => c.TotalOrdenes > 0);
            vm.TotalIngresos   = vm.Clientes.Sum(c => c.IngresosGenerados);
            vm.Paises          = vm.Clientes.Select(c => c.Pais).Distinct().OrderBy(p => p).ToList();

            // País con mayor ingreso acumulado
            vm.PaisPrincipal = vm.Clientes
                .GroupBy(c => c.Pais)
                .OrderByDescending(g => g.Sum(c => c.IngresosGenerados))
                .Select(g => g.Key)
                .FirstOrDefault() ?? "—";
        }
        catch (MySqlException ex)
        {
            _logger.LogError(ex, "Error de MySQL al cargar clientes");
            vm.TieneError   = true;
            vm.MensajeError = ex.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inesperado al cargar clientes");
            vm.TieneError   = true;
            vm.MensajeError = "Error inesperado al conectar con la base de datos.";
        }
        return vm;
    }
}
