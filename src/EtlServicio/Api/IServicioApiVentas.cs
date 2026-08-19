namespace EtlServicio.Api;

public interface IServicioApiVentas
{
    Task<List<ClienteApiDto>>  ObtenerClientesAsync();
    Task<List<ProductoApiDto>> ObtenerProductosAsync();
}
