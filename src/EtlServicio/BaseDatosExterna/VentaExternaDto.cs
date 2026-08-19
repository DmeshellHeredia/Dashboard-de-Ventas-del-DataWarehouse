namespace EtlServicio.BaseDatosExterna;

public class VentaExternaDto
{
    public int      OrdenId    { get; set; }
    public int      ClienteId  { get; set; }
    public int      ProductoId { get; set; }
    public DateTime FechaOrden { get; set; }
    public string   Estado     { get; set; } = string.Empty;
    public int      Cantidad   { get; set; }
    public decimal  PrecioUnit { get; set; }
    public decimal  Total      { get; set; }
    public string   Sucursal   { get; set; } = string.Empty;
}
