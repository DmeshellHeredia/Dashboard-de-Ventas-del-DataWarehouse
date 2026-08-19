namespace EtlServicio.BaseDatosExterna;

public interface IServicioBaseExterna
{
    Task<List<VentaExternaDto>> ObtenerVentasAsync();
}
