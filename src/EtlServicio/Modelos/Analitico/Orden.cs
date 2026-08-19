namespace EtlServicio.Modelos.Analitico;

public class Orden
{
    public int      OrdenId    { get; set; }
    public int      ClienteId  { get; set; }
    public DateTime FechaOrden { get; set; }
    public string   Estado     { get; set; } = string.Empty;

    /// Clave subrogada a dim_tiempo (AAAAMMDD), derivada de FechaOrden.
    public int FechaId => FechaOrden.Year * 10000 + FechaOrden.Month * 100 + FechaOrden.Day;
}
