using System.Net.Http.Json;
using EtlServicio.Configuracion;
using Microsoft.Extensions.Logging;

namespace EtlServicio.Api;

public class ServicioApiVentas : IServicioApiVentas
{
    private readonly HttpClient                      _http;
    private readonly ConfiguracionFuentesAdicionales _config;
    private readonly ILogger<ServicioApiVentas>      _logger;

    public ServicioApiVentas(
        HttpClient                      http,
        ConfiguracionFuentesAdicionales config,
        ILogger<ServicioApiVentas>      logger)
    {
        _http   = http;
        _config = config;
        _logger = logger;
    }

    public async Task<List<ClienteApiDto>> ObtenerClientesAsync()
    {
        try
        {
            var resultado = await _http.GetFromJsonAsync<List<ClienteApiDto>>(_config.UrlClientesApi);
            _logger.LogInformation("API: {Count} clientes obtenidos desde {Url}",
                resultado?.Count ?? 0, _config.UrlClientesApi);
            return resultado ?? [];
        }
        catch (Exception ex)
        {
            _logger.LogWarning("No se pudo conectar a la API de clientes ({Url}): {Mensaje}. Se continúa sin datos adicionales.",
                _config.UrlClientesApi, ex.Message);
            return [];
        }
    }

    public async Task<List<ProductoApiDto>> ObtenerProductosAsync()
    {
        try
        {
            var resultado = await _http.GetFromJsonAsync<List<ProductoApiDto>>(_config.UrlProductosApi);
            _logger.LogInformation("API: {Count} productos obtenidos desde {Url}",
                resultado?.Count ?? 0, _config.UrlProductosApi);
            return resultado ?? [];
        }
        catch (Exception ex)
        {
            _logger.LogWarning("No se pudo conectar a la API de productos ({Url}): {Mensaje}. Se continúa sin datos adicionales.",
                _config.UrlProductosApi, ex.Message);
            return [];
        }
    }
}
