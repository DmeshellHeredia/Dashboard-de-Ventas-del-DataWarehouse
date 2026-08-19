using EtlServicio.Configuracion;
using Microsoft.Extensions.Logging;
using MySql.Data.MySqlClient;

namespace EtlServicio.BaseDatosExterna;

public class ServicioBaseExterna : IServicioBaseExterna
{
    private readonly ILogger<ServicioBaseExterna>    _logger;
    private readonly ConfiguracionFuentesAdicionales _config;

    public ServicioBaseExterna(
        ILogger<ServicioBaseExterna>    logger,
        ConfiguracionFuentesAdicionales config)
    {
        _logger = logger;
        _config = config;
    }

    public async Task<List<VentaExternaDto>> ObtenerVentasAsync()
    {
        var ventas = new List<VentaExternaDto>();

        try
        {
            await using var conexion = new MySqlConnection(_config.CadenaConexionBaseExterna);
            await conexion.OpenAsync();

            const string sql = """
                SELECT orden_id, cliente_id, producto_id,
                       fecha_orden, estado, cantidad,
                       precio_unit, total, sucursal
                FROM   ventas_historicas_externas
                ORDER BY orden_id, id
                """;

            await using var cmd = new MySqlCommand(sql, conexion);
            await using var lector = await cmd.ExecuteReaderAsync();

            while (await lector.ReadAsync())
            {
                ventas.Add(new VentaExternaDto
                {
                    OrdenId    = lector.GetInt32(lector.GetOrdinal("orden_id")),
                    ClienteId  = lector.GetInt32(lector.GetOrdinal("cliente_id")),
                    ProductoId = lector.GetInt32(lector.GetOrdinal("producto_id")),
                    FechaOrden = lector.GetDateTime(lector.GetOrdinal("fecha_orden")),
                    Estado     = lector.GetString(lector.GetOrdinal("estado")),
                    Cantidad   = lector.GetInt32(lector.GetOrdinal("cantidad")),
                    PrecioUnit = lector.GetDecimal(lector.GetOrdinal("precio_unit")),
                    Total      = lector.GetDecimal(lector.GetOrdinal("total")),
                    Sucursal   = lector.GetString(lector.GetOrdinal("sucursal")),
                });
            }

            _logger.LogInformation(
                "Base externa: {N} líneas leídas desde ventas_externa.ventas_historicas_externas",
                ventas.Count);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                "No se pudo conectar a la base de datos externa ({Msg}). Se continúa sin datos externos.",
                ex.Message);
        }

        return ventas;
    }
}
