namespace EtlServicio.Configuracion;

public class ConfiguracionPruebaRendimiento
{
    /// Si es true, ejecuta la prueba de rendimiento en lugar del ETL normal.
    public bool Habilitar { get; set; } = false;

    /// "Staging"  → solo mide inserción en staging (prueba original).
    /// "Completa" → pipeline end-to-end: generación → staging → transformación → analítico.
    public string Modo { get; set; } = "Staging";

    /// Registros objetivo totales (suma de clientes + productos + órdenes + detalles).
    public int CantidadObjetivoRegistros { get; set; } = 100_000;

    /// true = usar ventas_staging_perf / ventas_analitico_perf (no contamina datos reales).
    public bool UsarBasesSeparadas { get; set; } = true;

    /// Cadena de conexión a ventas_staging_perf (solo para Modo = "Completa").
    public string CadenaConexionStagingPerf   { get; set; } = string.Empty;

    /// Cadena de conexión a ventas_analitico_perf (solo para Modo = "Completa").
    public string CadenaConexionAnaliticoPerf { get; set; } = string.Empty;

    /// Derivado: true cuando el modo es solo staging.
    public bool SoloProbarStaging => Modo != "Completa";
}
