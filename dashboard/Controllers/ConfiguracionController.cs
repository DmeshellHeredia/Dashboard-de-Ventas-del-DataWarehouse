using Dashboard.Services;
using Microsoft.AspNetCore.Mvc;

namespace Dashboard.Controllers;

public class ConfiguracionController : Controller
{
    private readonly ConfiguracionServicio            _servicio;
    private readonly ILogger<ConfiguracionController> _logger;

    public ConfiguracionController(ConfiguracionServicio servicio, ILogger<ConfiguracionController> logger)
    {
        _servicio = servicio;
        _logger   = logger;
    }

    public async Task<IActionResult> Index()
    {
        var modelo = await _servicio.ObtenerEstadoAsync();
        return View(modelo);
    }
}
