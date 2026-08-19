namespace EtlServicio.Modelos.Analitico;

public class Cliente
{
    public int    ClienteId { get; set; }
    public string Nombre    { get; set; } = string.Empty;
    public string Apellido  { get; set; } = string.Empty;
    public string Correo    { get; set; } = string.Empty;
    public string Telefono  { get; set; } = string.Empty;
    public string Ciudad    { get; set; } = string.Empty;
    public string Pais      { get; set; } = string.Empty;
}
