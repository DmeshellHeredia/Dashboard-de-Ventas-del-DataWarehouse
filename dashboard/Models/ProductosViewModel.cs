namespace Dashboard.Models;

public class ProductosViewModel
{
    public bool   TieneError   { get; set; }
    public string MensajeError { get; set; } = string.Empty;

    public List<ProductoItemViewModel> Productos   { get; set; } = [];
    public List<string>                Categorias  { get; set; } = [];

    public bool SinProductos => !TieneError && Productos.Count == 0;

    // Totales calculados en el servicio
    public int     TotalProductos       { get; set; }
    public int     TotalCategorias      { get; set; }
    public int     TotalUnidadesVendidas { get; set; }
    public decimal TotalIngresos        { get; set; }

    // Productos con rotación cero — nunca vendidos (equivale a vw_productos_sin_ventas)
    public List<ProductoItemViewModel> ProductosSinVentas =>
        Productos.Where(p => p.UnidadesVendidas == 0)
                 .OrderBy(p => p.Categoria).ThenBy(p => p.NombreProducto).ToList();

    public int TotalSinVentas => ProductosSinVentas.Count;
}

public class ProductoItemViewModel
{
    public int     ProductoId           { get; set; }
    public string  NombreProducto       { get; set; } = string.Empty;
    public string  Categoria            { get; set; } = string.Empty;
    public decimal Precio               { get; set; }
    public int     Existencias          { get; set; }
    public int     UnidadesVendidas     { get; set; }
    public decimal IngresosConfirmados  { get; set; }
}
