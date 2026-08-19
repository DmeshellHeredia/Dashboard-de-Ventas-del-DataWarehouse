namespace Dashboard.Models;

public class ReporteViewModel
{
    public bool   TieneError   { get; set; }
    public string MensajeError { get; set; } = string.Empty;

    public List<EjecucionEtlViewModel> Ejecuciones { get; set; } = [];

    public EjecucionEtlViewModel? UltimaEjecucion => Ejecuciones.FirstOrDefault();

    public bool SinEjecuciones => !TieneError && Ejecuciones.Count == 0;
}

public class EjecucionEtlViewModel
{
    public int       EjecucionId         { get; set; }
    public string    NombreProceso       { get; set; } = string.Empty;
    public DateTime  FechaInicio         { get; set; }
    public DateTime? FechaFin            { get; set; }
    public int       DuracionSegundos    { get; set; }
    public int       RegistrosLeidos     { get; set; }
    public int       RegistrosValidos    { get; set; }
    public int       RegistrosRechazados { get; set; }
    public string    Estado              { get; set; } = string.Empty;
    public string    Mensaje             { get; set; } = string.Empty;

    public string DuracionFormateada => DuracionSegundos >= 60
        ? $"{DuracionSegundos / 60}m {DuracionSegundos % 60}s"
        : $"{DuracionSegundos}s";

    public string ClaseBadge => Estado switch
    {
        "COMPLETADO" => "badge-completado",
        "ERROR"      => "badge-error",
        "EN_PROCESO" => "badge-en-proceso",
        _            => "badge-otro",
    };
}
