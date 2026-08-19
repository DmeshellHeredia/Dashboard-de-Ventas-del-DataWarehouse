namespace Dashboard.Models;

public class EstadoSistemaViewModel
{
    public DateTime FechaConsulta { get; set; } = DateTime.Now;

    public ComponenteEstado BaseDatos    { get; set; } = new("MySQL — ventas_analitico", "bi-database");
    public ComponenteEstado VistasSql    { get; set; } = new("Vistas SQL analíticas",   "bi-diagram-3");
    public ComponenteEstado ApiLocal     { get; set; } = new("API REST local",            "bi-plug");
    public ComponenteEstado BaseExterna  { get; set; } = new("Base externa (ventas_externa)", "bi-hdd-network");

    // Información de la BD sin secretos
    public string ServidorBd   { get; set; } = string.Empty;
    public string NombreBd     { get; set; } = string.Empty;
    public string UsuarioBd    { get; set; } = string.Empty;

    // Conteos de entidades
    public int TotalProductos { get; set; }
    public int TotalClientes  { get; set; }

    // API
    public string UrlApi { get; set; } = "http://localhost:5100";
}

public class ComponenteEstado
{
    public string Nombre  { get; set; }
    public string Icono   { get; set; }
    public bool?  Ok      { get; set; }          // null = no aplicable / sin intentar
    public string Mensaje { get; set; } = string.Empty;

    public string ClaseBadge => Ok switch
    {
        true  => "badge-completado",
        false => "badge-error",
        null  => "badge-otro",
    };

    public string Etiqueta => Ok switch
    {
        true  => "OK",
        false => "Error",
        null  => "N/A",
    };

    public ComponenteEstado(string nombre, string icono)
    {
        Nombre = nombre;
        Icono  = icono;
    }
}
