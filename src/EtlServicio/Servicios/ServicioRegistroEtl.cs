using EtlServicio.Configuracion;
using Microsoft.Extensions.Logging;
using MySql.Data.MySqlClient;

namespace EtlServicio.Servicios;

public class ServicioRegistroEtl
{
    private readonly ILogger<ServicioRegistroEtl> _logger;
    private readonly string _conexion;

    public ServicioRegistroEtl(ILogger<ServicioRegistroEtl> logger, ConfiguracionEtl config)
    {
        _logger   = logger;
        _conexion = config.CadenaConexionStaging;
    }

    // Inserta un nuevo registro EN_PROCESO y retorna el ID generado.
    public async Task<int> IniciarEjecucionAsync(string nombreProceso)
    {
        await using var conn = new MySqlConnection(_conexion);
        await conn.OpenAsync();

        const string sqlInsert =
            "INSERT INTO ctrl_ejecuciones_etl (nombre_proceso, fecha_inicio, estado) " +
            "VALUES (@nombre, NOW(), 'EN_PROCESO')";

        await using (var cmd = new MySqlCommand(sqlInsert, conn))
        {
            cmd.Parameters.AddWithValue("@nombre", nombreProceso);
            await cmd.ExecuteNonQueryAsync();
        }

        int id;
        await using (var cmd = new MySqlCommand("SELECT LAST_INSERT_ID()", conn))
        {
            id = Convert.ToInt32(await cmd.ExecuteScalarAsync());
        }

        _logger.LogInformation("Ejecución ETL registrada en ctrl_ejecuciones_etl — ID: {Id}", id);
        return id;
    }

    // Marca la ejecución como COMPLETADO con todos los contadores.
    public async Task MarcarCompletadoAsync(int id, int leidos, int validos, int rechazados)
    {
        var mensaje = $"Proceso completado. Leídos: {leidos}, válidos: {validos}, rechazados: {rechazados}.";
        await ActualizarAsync(id, "COMPLETADO", leidos, validos, rechazados, mensaje);

        _logger.LogInformation(
            "Ejecución ID {Id} → COMPLETADO | Leídos: {L} | Válidos: {V} | Rechazados: {R}",
            id, leidos, validos, rechazados);
    }

    // Marca la ejecución como ERROR con el mensaje de excepción.
    public async Task MarcarErrorAsync(int id, string mensajeError,
        int leidos = 0, int validos = 0, int rechazados = 0)
    {
        await ActualizarAsync(id, "ERROR", leidos, validos, rechazados, mensajeError);
        _logger.LogError("Ejecución ID {Id} → ERROR registrado: {Mensaje}", id, mensajeError);
    }

    private async Task ActualizarAsync(
        int id, string estado, int leidos, int validos, int rechazados, string mensaje)
    {
        await using var conn = new MySqlConnection(_conexion);
        await conn.OpenAsync();

        const string sql =
            "UPDATE ctrl_ejecuciones_etl " +
            "SET fecha_fin            = NOW(), " +
            "    registros_leidos     = @leidos, " +
            "    registros_validos    = @validos, " +
            "    registros_rechazados = @rechazados, " +
            "    estado               = @estado, " +
            "    mensaje              = @mensaje " +
            "WHERE id = @id";

        await using var cmd = new MySqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@id",          id);
        cmd.Parameters.AddWithValue("@estado",       estado);
        cmd.Parameters.AddWithValue("@leidos",       leidos);
        cmd.Parameters.AddWithValue("@validos",      validos);
        cmd.Parameters.AddWithValue("@rechazados",   rechazados);
        cmd.Parameters.AddWithValue("@mensaje",      mensaje);

        await cmd.ExecuteNonQueryAsync();
    }
}
