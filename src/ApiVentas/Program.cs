using ApiVentas.Datos;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new()
    {
        Title       = "API de Ventas — Sucursal Adicional",
        Version     = "v1",
        Description =
            "API REST local de **solo lectura** que representa una sucursal adicional.\n\n" +
            "El ETL (`src/EtlServicio`) la consume en la Fase 1 para enriquecer el pipeline " +
            "con clientes y productos que no están en los archivos CSV del sistema principal.\n\n" +
            "**Aclaración:** no hay proveedor externo real. Los datos los sirve este mismo proyecto. " +
            "No hay POST, PUT ni DELETE porque la función de esta API es servir datos al ETL, " +
            "no administrar registros.",
    });
});

var app = builder.Build();

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "API Ventas v1");
    c.DocumentTitle = "API Ventas — Sucursal Adicional";
});

// ── GET /api/clientes ────────────────────────────────────────────────────────

app.MapGet("/api/clientes", () =>
{
    return Results.Ok(ClientesData.Obtener());
})
.WithName("ListarClientes")
.WithSummary("Lista todos los clientes")
.WithDescription("Devuelve los 15 clientes de la sucursal adicional (IDs 90001–90015). " +
                 "El ETL los fusiona con los del CSV evitando duplicados por ID.")
.WithTags("Clientes")
.Produces<List<ClienteRespuesta>>(200);

// ── GET /api/clientes/{id} ───────────────────────────────────────────────────

app.MapGet("/api/clientes/{id:int}", (int id) =>
{
    var cliente = ClientesData.Obtener().FirstOrDefault(c => c.ClienteId == id);
    return cliente is not null ? Results.Ok(cliente) : Results.NotFound();
})
.WithName("ObtenerClientePorId")
.WithSummary("Cliente por ID")
.WithDescription("Devuelve un cliente por su ID. Devuelve 404 si el ID no existe en esta sucursal.")
.WithTags("Clientes")
.Produces<ClienteRespuesta>(200)
.Produces(404);

// ── GET /api/productos ───────────────────────────────────────────────────────

app.MapGet("/api/productos", () =>
{
    return Results.Ok(ProductosData.Obtener());
})
.WithName("ListarProductos")
.WithSummary("Lista todos los productos")
.WithDescription("Devuelve los 10 productos de la sucursal adicional (IDs 90001–90010). " +
                 "El ETL los fusiona con los del CSV evitando duplicados por ID.")
.WithTags("Productos")
.Produces<List<ProductoRespuesta>>(200);

// ── GET /api/productos/{id} ──────────────────────────────────────────────────

app.MapGet("/api/productos/{id:int}", (int id) =>
{
    var producto = ProductosData.Obtener().FirstOrDefault(p => p.ProductoId == id);
    return producto is not null ? Results.Ok(producto) : Results.NotFound();
})
.WithName("ObtenerProductoPorId")
.WithSummary("Producto por ID")
.WithDescription("Devuelve un producto por su ID. Devuelve 404 si el ID no existe en esta sucursal.")
.WithTags("Productos")
.Produces<ProductoRespuesta>(200)
.Produces(404);

// ── GET /api/estado ──────────────────────────────────────────────────────────

app.MapGet("/api/estado", () =>
{
    var clientes = ClientesData.Obtener();
    var productos = ProductosData.Obtener();
    return Results.Ok(new
    {
        Nombre           = "API de Ventas — Sucursal Adicional",
        Estado           = "OK",
        TotalClientes    = clientes.Count,
        TotalProductos   = productos.Count,
        FechaConsulta    = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss UTC"),
        Nota             = "API local usada como fuente adicional del ETL. Solo lectura.",
    });
})
.WithName("ObtenerEstado")
.WithSummary("Estado de la API")
.WithDescription("Devuelve el estado operativo de la API y la cantidad de registros disponibles por entidad.")
.WithTags("Estado")
.Produces(200);

// ── GET / ────────────────────────────────────────────────────────────────────

app.MapGet("/", () => Results.Ok(new
{
    Nombre    = "API de Ventas — Sucursal Adicional",
    Version   = "1.0",
    Swagger   = "http://localhost:5100/swagger",
    Endpoints = new[]
    {
        "GET /api/clientes",
        "GET /api/clientes/{id}",
        "GET /api/productos",
        "GET /api/productos/{id}",
        "GET /api/estado",
    },
}))
.ExcludeFromDescription();

// Al iniciar, mostrar en consola el enlace directo a Swagger (clickeable).
app.Lifetime.ApplicationStarted.Register(() =>
{
    Console.WriteLine();
    Console.WriteLine("  ===========================================================");
    Console.WriteLine("   Swagger UI:  http://localhost:5100/swagger");
    Console.WriteLine("  ===========================================================");
    Console.WriteLine();
});

app.Run("http://localhost:5100");
