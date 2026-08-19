namespace EtlServicio.Configuracion;

public class ConfiguracionEtl
{
    public string CadenaConexionStaging    { get; set; } = string.Empty;
    public string CadenaConexionAnalitico  { get; set; } = string.Empty;

    //  Origen de la FASE 1 (Extracción):
    //    "Csv"  → lee los archivos planos de RutaArchivosCSV (comportamiento histórico).
    //    "Oltp" → lee la base TRANSACCIONAL ventas_oltp (flujo OLTP → staging → analítico).
    public string OrigenPrincipal          { get; set; } = "oltp";
    public string CadenaConexionOltp       { get; set; } = string.Empty;

    //  Sembrado inicial del OLTP:
    //    true  → en lugar del ETL normal, carga ventas_oltp desde los CSV
    //            (normalizando catálogos) y termina. Ejecutar UNA vez.
    //    false → comportamiento normal del ETL.
    public bool   SembrarOltpDesdeCsv      { get; set; } = false;

    public string RutaArchivosCSV          { get; set; } = string.Empty;
    public int    TamanioLote              { get; set; } = 1000;
    public bool   LimpiarStagingAlInicio   { get; set; } = true;
}
