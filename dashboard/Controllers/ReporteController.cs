using Dashboard.Services;
using Microsoft.AspNetCore.Mvc;

namespace Dashboard.Controllers;

public class ReporteController : Controller
{
    private readonly ReporteServicio            _servicio;
    private readonly ILogger<ReporteController> _logger;

    public ReporteController(ReporteServicio servicio, ILogger<ReporteController> logger)
    {
        _servicio = servicio;
        _logger   = logger;
    }

    public async Task<IActionResult> Index()
    {
        var modelo = await _servicio.ObtenerReporteAsync();
        return View(modelo);
    }
}
