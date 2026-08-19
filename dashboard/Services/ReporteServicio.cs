using Dashboard.Models;
using MySql.Data.MySqlClient;

namespace Dashboard.Services;

public class ReporteServicio
{
    private readonly string                  _conexion;
    private readonly ILogger<ReporteServicio> _logger;

    public ReporteServicio(IConfiguration config, ILogger<ReporteServicio> logger)
    {
        _logger   = logger;
        _conexion = config.GetConnectionString("Analitico")
            ?? throw new InvalidOperationException("Falta la cadena de conexión 'Analitico' en appsettings.json.");
    }

    public async Task<ReporteViewModel> ObtenerReporteAsync()
    {
        var vm = new ReporteViewModel();
        try
        {
            await using var conn = new MySqlConnection(_conexion);
            await conn.OpenAsync();

            const string sql = """
                SELECT ejecucion_id, nombre_proceso, fecha_inicio, fecha_fin,
                       duracion_segundos, registros_leidos, registros_validos,
                       registros_rechazados, estado, mensaje
                FROM vw_ejecuciones_etl
                ORDER BY fecha_inicio DESC
                LIMIT 20
                """;

            await using var cmd = new MySqlCommand(sql, conn);
            await using var r   = (MySqlDataReader)await cmd.ExecuteReaderAsync();

            while (await r.ReadAsync())
            {
                int ordFechaFin = r.GetOrdinal("fecha_fin");
                int ordMensaje  = r.GetOrdinal("mensaje");

                vm.Ejecuciones.Add(new EjecucionEtlViewModel
                {
                    EjecucionId         = r.GetInt32("ejecucion_id"),
                    NombreProceso       = r.GetString("nombre_proceso"),
                    FechaInicio         = r.GetDateTime("fecha_inicio"),
                    FechaFin            = r.IsDBNull(ordFechaFin) ? null : r.GetDateTime(ordFechaFin),
                    DuracionSegundos    = r.GetInt32("duracion_segundos"),
                    RegistrosLeidos     = r.GetInt32("registros_leidos"),
                    RegistrosValidos    = r.GetInt32("registros_validos"),
                    RegistrosRechazados = r.GetInt32("registros_rechazados"),
                    Estado              = r.GetString("estado"),
                    Mensaje             = r.IsDBNull(ordMensaje) ? "" : r.GetString(ordMensaje),
                });
            }
        }
        catch (MySqlException ex)
        {
            _logger.LogError(ex, "Error de MySQL al cargar el reporte ETL");
            vm.TieneError   = true;
            vm.MensajeError = ex.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inesperado al cargar el reporte ETL");
            vm.TieneError   = true;
            vm.MensajeError = "Error inesperado al conectar con la base de datos.";
        }
        return vm;
    }
}
