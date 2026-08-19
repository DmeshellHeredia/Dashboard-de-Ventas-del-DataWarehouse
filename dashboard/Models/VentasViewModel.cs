namespace Dashboard.Models;

public class VentasViewModel
{
    public bool   TieneError   { get; set; }
    public string MensajeError { get; set; } = string.Empty;

    public bool SinDatos =>
        !TieneError
        && Resumen.TotalOrdenes == 0
        && PorCategoria.Count   == 0
        && PorMes.Count         == 0;

    public DateTime? FechaCarga { get; set; }

    public ResumenGeneral       Resumen      { get; set; } = new();
    public List<VentaCategoria> PorCategoria { get; set; } = [];
    public List<VentaMes>       PorMes       { get; set; } = [];
    public List<TopProducto>    TopProductos { get; set; } = [];
    public List<OrdenEstado>    PorEstado    { get; set; } = [];

    // Vistas complementarias
    public List<CategoriaParticipacion> ParticipacionCat { get; set; } = [];
    public List<CrecimientoMes>         Crecimiento      { get; set; } = [];
    public List<VentaCiudad>            PorCiudad        { get; set; } = [];
    public List<VentaTrimestre>         PorTrimestre     { get; set; } = [];
}

public class CategoriaParticipacion
{
    public string  Categoria  { get; set; } = string.Empty;
    public decimal Porcentaje { get; set; }
}

public class CrecimientoMes
{
    public string  Periodo        { get; set; } = string.Empty;
    public decimal CrecimientoPct { get; set; }
}

public class VentaCiudad
{
    public string  Ciudad        { get; set; } = string.Empty;
    public string  Pais          { get; set; } = string.Empty;
    public decimal IngresosTotal { get; set; }
}

public class VentaTrimestre
{
    public string  Periodo       { get; set; } = string.Empty;
    public decimal IngresosTotal { get; set; }
}

public class ResumenGeneral
{
    public int     TotalOrdenes      { get; set; }
    public int     ClientesActivos   { get; set; }
    public int     ProductosVendidos { get; set; }
    public decimal IngresosTotal     { get; set; }
    public decimal TicketPromedio    { get; set; }
    public string  PrimerVenta       { get; set; } = string.Empty;
    public string  UltimaVenta       { get; set; } = string.Empty;
}

public class VentaCategoria
{
    public string  Categoria        { get; set; } = string.Empty;
    public decimal IngresosTotal    { get; set; }
    public int     UnidadesVendidas { get; set; }
}

public class VentaMes
{
    public string  Periodo       { get; set; } = string.Empty;
    public decimal IngresosTotal { get; set; }
    public int     TotalOrdenes  { get; set; }
}

public class TopProducto
{
    public string  NombreProducto   { get; set; } = string.Empty;
    public string  Categoria        { get; set; } = string.Empty;
    public int     UnidadesVendidas { get; set; }
    public decimal IngresosTotal    { get; set; }
}

public class OrdenEstado
{
    public string  Estado     { get; set; } = string.Empty;
    public int     Cantidad   { get; set; }
    public decimal Porcentaje { get; set; }
}
