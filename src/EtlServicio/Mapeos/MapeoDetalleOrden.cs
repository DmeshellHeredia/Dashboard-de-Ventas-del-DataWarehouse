using CsvHelper.Configuration;
using EtlServicio.Modelos.Staging;

namespace EtlServicio.Mapeos;

public sealed class MapeoDetalleOrden : ClassMap<DetalleOrdenStaging>
{
    public MapeoDetalleOrden()
    {
        Map(m => m.OrdenId).Name("OrderID");
        Map(m => m.ProductoId).Name("ProductID");
        Map(m => m.Cantidad).Name("Quantity");
        Map(m => m.PrecioTotalCsv).Name("TotalPrice");
    }
}
