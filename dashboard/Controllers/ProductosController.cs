using Dashboard.Services;
using Microsoft.AspNetCore.Mvc;

namespace Dashboard.Controllers;

public class ProductosController : Controller
{
    private readonly ProductosServicio            _servicio;
    private readonly ILogger<ProductosController> _logger;

    public ProductosController(ProductosServicio servicio, ILogger<ProductosController> logger)
    {
        _servicio = servicio;
        _logger   = logger;
    }

    public async Task<IActionResult> Index()
    {
        var modelo = await _servicio.ObtenerProductosAsync();
        return View(modelo);
    }
}
