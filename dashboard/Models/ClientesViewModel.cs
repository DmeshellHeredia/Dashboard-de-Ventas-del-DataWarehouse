namespace Dashboard.Models;

public class ClientesViewModel
{
    public bool   TieneError   { get; set; }
    public string MensajeError { get; set; } = string.Empty;

    public List<ClienteItemViewModel> Clientes { get; set; } = [];
    public List<string>               Paises   { get; set; } = [];

    public bool SinClientes => !TieneError && Clientes.Count == 0;

    public int     TotalClientes    { get; set; }
    public int     ClientesActivos  { get; set; }
    public decimal TotalIngresos    { get; set; }
    public string  PaisPrincipal    { get; set; } = string.Empty;

    // % del total de ingresos que concentra el Top 5 de clientes
    // (vw_participacion_top5_clientes)
    public decimal PorcentajeTop5   { get; set; }
}

public class ClienteItemViewModel
{
    public int     ClienteId         { get; set; }
    public string  NombreCompleto    { get; set; } = string.Empty;
    public string  Correo            { get; set; } = string.Empty;
    public string  Ciudad            { get; set; } = string.Empty;
    public string  Pais              { get; set; } = string.Empty;
    public int     TotalOrdenes      { get; set; }
    public int     UnidadesCompradas { get; set; }
    public decimal IngresosGenerados { get; set; }

    // Derivados por cliente (equivalente a vw_resumen_cliente)
    public decimal TicketPromedio          => TotalOrdenes > 0 ? Math.Round(IngresosGenerados / TotalOrdenes, 2) : 0m;
    public decimal ProductosPorTransaccion => TotalOrdenes > 0 ? Math.Round((decimal)UnidadesCompradas / TotalOrdenes, 2) : 0m;
}
