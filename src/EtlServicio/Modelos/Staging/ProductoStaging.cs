namespace EtlServicio.Modelos.Staging;

public class ProductoStaging
{
    public int     ProductoId     { get; set; }
    public string  NombreProducto { get; set; } = string.Empty;
    public string  Categoria      { get; set; } = string.Empty;
    public decimal Precio         { get; set; }
    public int     Existencias    { get; set; }
    public string  EstadoCarga    { get; set; } = "CARGADO";
    public string? ErrorDetalle   { get; set; }
}
