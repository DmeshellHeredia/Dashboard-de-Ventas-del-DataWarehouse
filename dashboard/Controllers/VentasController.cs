using Dashboard.Services;
using Microsoft.AspNetCore.Mvc;

namespace Dashboard.Controllers;

public class VentasController : Controller
{
    private readonly VentasServicio            _servicio;
    private readonly ILogger<VentasController> _logger;

    public VentasController(VentasServicio servicio, ILogger<VentasController> logger)
    {
        _servicio = servicio;
        _logger   = logger;
    }

    public async Task<IActionResult> Index()
    {
        var modelo = await _servicio.ObtenerDashboardAsync();
        return View(modelo);
    }

    [HttpGet]
    public async Task<IActionResult> DatosJson()
    {
        var modelo = await _servicio.ObtenerDashboardAsync();
        if (modelo.TieneError)
            return StatusCode(503, new { error = modelo.MensajeError });
        return Json(modelo);
    }
}
