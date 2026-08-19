using CsvHelper.Configuration;
using EtlServicio.Modelos.Staging;

namespace EtlServicio.Mapeos;

public sealed class MapeoOrden : ClassMap<OrdenStaging>
{
    public MapeoOrden()
    {
        Map(m => m.OrdenId).Name("OrderID");
        Map(m => m.ClienteId).Name("CustomerID");
        Map(m => m.FechaOrden).Name("OrderDate");
        Map(m => m.Estado).Name("Status");
    }
}
