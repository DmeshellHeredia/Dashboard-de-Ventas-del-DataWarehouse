namespace EtlServicio.Modelos.Staging;

public class DetalleOrdenStaging
{
    public int     OrdenId       { get; set; }
    public int     ProductoId    { get; set; }
    public int     Cantidad      { get; set; }
    public decimal PrecioTotalCsv { get; set; }
    public string  EstadoCarga   { get; set; } = "CARGADO";
    public string? ErrorDetalle  { get; set; }
}
