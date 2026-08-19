using Dashboard.Services;
using Microsoft.AspNetCore.Mvc;

namespace Dashboard.Controllers;

public class ClientesController : Controller
{
    private readonly ClientesServicio            _servicio;
    private readonly ILogger<ClientesController> _logger;

    public ClientesController(ClientesServicio servicio, ILogger<ClientesController> logger)
    {
        _servicio = servicio;
        _logger   = logger;
    }

    public async Task<IActionResult> Index()
    {
        var modelo = await _servicio.ObtenerClientesAsync();
        return View(modelo);
    }
}
