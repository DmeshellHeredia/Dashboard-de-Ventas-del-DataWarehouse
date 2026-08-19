namespace EtlServicio.Modelos;

public class EstadisticasTransformacion
{
    public string Entidad        { get; init; } = string.Empty;
    public int    TotalRecibidos { get; set; }
    public int    Validos        { get; set; }
    public int    Duplicados     { get; set; }

    // Total rechazados = diferencia entre recibidos y válidos (incluye duplicados)
    public int RechazadosTotal => TotalRecibidos - Validos;

    // Desglose exclusivo de Órdenes
    public int RechazadosPorClienteInexistente  { get; set; }
    public int RechazadosPorFechaInvalida        { get; set; }

    // Desglose exclusivo de DetallesOrden
    public int RechazadosPorOrdenInexistente     { get; set; }
    public int RechazadosPorProductoInexistente  { get; set; }
    public int RechazadosPorCantidadInvalida     { get; set; }

    // Diferencias entre TotalPrice del CSV y el Total recalculado (Cantidad × Precio catálogo)
    public int DiferenciasPrecio { get; set; }

    public List<string> EjemplosErrores { get; } = new();

    public void AgregarEjemplo(string ejemplo)
    {
        if (EjemplosErrores.Count < 5)
            EjemplosErrores.Add(ejemplo);
    }
}
