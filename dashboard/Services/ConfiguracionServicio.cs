using Dashboard.Models;
using MySql.Data.MySqlClient;

namespace Dashboard.Services;

public class ConfiguracionServicio
{
    private readonly string                       _conexion;
    private readonly IHttpClientFactory           _http;
    private readonly ILogger<ConfiguracionServicio> _logger;

    public ConfiguracionServicio(
        IConfiguration             config,
        IHttpClientFactory         http,
        ILogger<ConfiguracionServicio> logger)
    {
        _conexion = config.GetConnectionString("Analitico")
            ?? throw new InvalidOperationException("Falta la cadena de conexión 'Analitico'.");
        _http   = http;
        _logger = logger;
    }

    public async Task<EstadoSistemaViewModel> ObtenerEstadoAsync()
    {
        var vm = new EstadoSistemaViewModel
        {
            FechaConsulta = DateTime.Now,
            ServidorBd    = ExtraerCampo(_conexion, "Server"),
            NombreBd      = ExtraerCampo(_conexion, "Database"),
            UsuarioBd     = ExtraerCampo(_conexion, "Uid"),
            UrlApi        = "http://localhost:5100",
        };

        //  1. MySQL ventas_analitico 
        try
        {
            await using var conn = new MySqlConnection(_conexion);
            await conn.OpenAsync();

            await using var cmdP = new MySqlCommand("SELECT COUNT(*) FROM dim_productos", conn);
            vm.TotalProductos = Convert.ToInt32(await cmdP.ExecuteScalarAsync());

            await using var cmdC = new MySqlCommand("SELECT COUNT(*) FROM dim_clientes", conn);
            vm.TotalClientes = Convert.ToInt32(await cmdC.ExecuteScalarAsync());

            vm.BaseDatos.Ok      = true;
            vm.BaseDatos.Mensaje = $"{vm.TotalProductos} productos · {vm.TotalClientes} clientes";

            //  2. Vistas SQL 
            try
            {
                await using var cmdV = new MySqlCommand(
                    "SELECT total_ordenes FROM vw_resumen_general LIMIT 1", conn);
                await cmdV.ExecuteScalarAsync();
                vm.VistasSql.Ok      = true;
                vm.VistasSql.Mensaje = "vw_resumen_general y vistas derivadas respondiendo";
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Vistas SQL no disponibles");
                vm.VistasSql.Ok      = false;
                vm.VistasSql.Mensaje = "Una o más vistas no responden. Ejecutar script 04_crear_vistas.sql.";
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo conectar a ventas_analitico");
            vm.BaseDatos.Ok      = false;
            vm.BaseDatos.Mensaje = "Sin conexión a MySQL. Verificar que el servidor esté en ejecución.";
            vm.VistasSql.Ok      = false;
            vm.VistasSql.Mensaje = "No consultable (sin conexión a la base de datos).";
        }

        //  3. API local 
        try
        {
            using var client = _http.CreateClient();
            client.Timeout   = TimeSpan.FromSeconds(3);
            using var resp   = await client.GetAsync($"{vm.UrlApi}/api/estado");
            vm.ApiLocal.Ok      = resp.IsSuccessStatusCode;
            vm.ApiLocal.Mensaje = resp.IsSuccessStatusCode
                ? $"Respondiendo en {vm.UrlApi}"
                : $"HTTP {(int)resp.StatusCode} — respuesta inesperada";
        }
        catch
        {
            vm.ApiLocal.Ok      = false;
            vm.ApiLocal.Mensaje = $"No disponible en {vm.UrlApi}. Ejecutar: cd src/ApiVentas && dotnet run";
        }

        //  4. Base externa 
        // El dashboard no tiene credenciales de ventas_externa.
        // La conexión a ventas_externa la gestiona exclusivamente el ETL.
        vm.BaseExterna.Ok      = null;
        vm.BaseExterna.Mensaje = "El dashboard no consulta ventas_externa directamente. " +
                                 "La conexión es gestionada por el ETL (etl_usuario, solo lectura).";

        return vm;
    }

    // Extrae un campo de la cadena de conexión sin exponer el valor completo.
    // Nunca llamar con "Pwd" ni "Password".
    private static string ExtraerCampo(string connStr, string campo)
    {
        foreach (var parte in connStr.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var kv = parte.Split('=', 2);
            if (kv.Length == 2 && kv[0].Trim().Equals(campo, StringComparison.OrdinalIgnoreCase))
                return kv[1].Trim();
        }
        return "—";
    }
}
