namespace EtlServicio.Api;

public class ProductoApiDto
{
    public int     ProductoId      { get; set; }
    public string  NombreProducto  { get; set; } = string.Empty;
    public string  Categoria       { get; set; } = string.Empty;
    public decimal Precio          { get; set; }
    public int     Existencias      { get; set; }
}
