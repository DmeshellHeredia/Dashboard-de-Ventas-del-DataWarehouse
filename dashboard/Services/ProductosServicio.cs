using Dashboard.Models;
using MySql.Data.MySqlClient;

namespace Dashboard.Services;

public class ProductosServicio
{
    private readonly string                    _conexion;
    private readonly ILogger<ProductosServicio> _logger;

    public ProductosServicio(IConfiguration config, ILogger<ProductosServicio> logger)
    {
        _logger   = logger;
        _conexion = config.GetConnectionString("Analitico")
            ?? throw new InvalidOperationException("Falta la cadena de conexión 'Analitico' en appsettings.json.");
    }

    public async Task<ProductosViewModel> ObtenerProductosAsync()
    {
        var vm = new ProductosViewModel();
        try
        {
            await using var conn = new MySqlConnection(_conexion);
            await conn.OpenAsync();

            // Todos los productos con sus ventas confirmadas (Shipped + Delivered via vw_detalle_ventas_validas)
            const string sql = """
                SELECT
                    p.producto_id,
                    p.nombre_producto,
                    p.categoria,
                    p.precio,
                    p.existencias,
                    COALESCE(SUM(v.cantidad), 0)       AS unidades_vendidas,
                    COALESCE(ROUND(SUM(v.total), 2), 0) AS ingresos_confirmados
                FROM dim_productos p
                LEFT JOIN vw_detalle_ventas_validas v ON v.producto_id = p.producto_id
                GROUP BY p.producto_id, p.nombre_producto, p.categoria, p.precio, p.existencias
                ORDER BY ingresos_confirmados DESC
                """;

            await using var cmd = new MySqlCommand(sql, conn);
            await using var r   = (MySqlDataReader)await cmd.ExecuteReaderAsync();

            while (await r.ReadAsync())
            {
                vm.Productos.Add(new ProductoItemViewModel
                {
                    ProductoId          = r.GetInt32("producto_id"),
                    NombreProducto      = r.GetString("nombre_producto"),
                    Categoria           = r.GetString("categoria"),
                    Precio              = r.GetDecimal("precio"),
                    Existencias         = r.GetInt32("existencias"),
                    UnidadesVendidas    = r.GetInt32("unidades_vendidas"),
                    IngresosConfirmados = r.GetDecimal("ingresos_confirmados"),
                });
            }

            vm.TotalProductos        = vm.Productos.Count;
            vm.TotalCategorias       = vm.Productos.Select(p => p.Categoria).Distinct().Count();
            vm.TotalUnidadesVendidas = vm.Productos.Sum(p => p.UnidadesVendidas);
            vm.TotalIngresos         = vm.Productos.Sum(p => p.IngresosConfirmados);
            vm.Categorias            = vm.Productos.Select(p => p.Categoria).Distinct().OrderBy(c => c).ToList();
        }
        catch (MySqlException ex)
        {
            _logger.LogError(ex, "Error de MySQL al cargar productos");
            vm.TieneError   = true;
            vm.MensajeError = ex.Message;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error inesperado al cargar productos");
            vm.TieneError   = true;
            vm.MensajeError = "Error inesperado al conectar con la base de datos.";
        }
        return vm;
    }
}
