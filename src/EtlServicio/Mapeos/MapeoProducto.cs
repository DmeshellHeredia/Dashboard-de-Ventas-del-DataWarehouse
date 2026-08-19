using CsvHelper.Configuration;
using EtlServicio.Modelos.Staging;

namespace EtlServicio.Mapeos;

public sealed class MapeoProducto : ClassMap<ProductoStaging>
{
    public MapeoProducto()
    {
        Map(m => m.ProductoId).Name("ProductID");
        Map(m => m.NombreProducto).Name("ProductName");
        Map(m => m.Categoria).Name("Category");
        Map(m => m.Precio).Name("Price");
        Map(m => m.Existencias).Name("Stock");
    }
}
