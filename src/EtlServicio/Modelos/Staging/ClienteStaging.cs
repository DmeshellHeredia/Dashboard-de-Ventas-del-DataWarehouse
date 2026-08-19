namespace EtlServicio.Modelos.Staging;

public class ClienteStaging
{
    public int    ClienteId  { get; set; }
    public string Nombre     { get; set; } = string.Empty;
    public string Apellido   { get; set; } = string.Empty;
    public string Correo     { get; set; } = string.Empty;
    public string Telefono   { get; set; } = string.Empty;
    public string Ciudad     { get; set; } = string.Empty;
    public string Pais       { get; set; } = string.Empty;
    public string EstadoCarga  { get; set; } = "CARGADO";
    public string? ErrorDetalle { get; set; }
}
