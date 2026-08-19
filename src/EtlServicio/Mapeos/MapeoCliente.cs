using CsvHelper.Configuration;
using EtlServicio.Modelos.Staging;

namespace EtlServicio.Mapeos;

// Mapea columnas en inglés del CSV a propiedades en español del modelo
public sealed class MapeoCliente : ClassMap<ClienteStaging>
{
    public MapeoCliente()
    {
        Map(m => m.ClienteId).Name("CustomerID");
        Map(m => m.Nombre).Name("FirstName");
        Map(m => m.Apellido).Name("LastName");
        Map(m => m.Correo).Name("Email");
        Map(m => m.Telefono).Name("Phone");
        Map(m => m.Ciudad).Name("City");
        Map(m => m.Pais).Name("Country");
    }
}
