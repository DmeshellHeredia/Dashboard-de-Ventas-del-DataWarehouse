namespace EtlServicio.Modelos.Analitico;

public class DetalleOrden
{
    public int     OrdenId    { get; set; }
    public int     ProductoId { get; set; }
    public int     Cantidad   { get; set; }
    public decimal PrecioUnit { get; set; }
    public decimal Total      { get; set; }  // Cantidad * PrecioUnit
}
