namespace EtlServicio.Modelos.Staging;

public class OrdenStaging
{
    public int    OrdenId     { get; set; }
    public int    ClienteId   { get; set; }
    public string FechaOrden  { get; set; } = string.Empty;  // texto crudo
    public string Estado      { get; set; } = string.Empty;
    public string EstadoCarga { get; set; } = "CARGADO";
    public string? ErrorDetalle { get; set; }
}
