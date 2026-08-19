using System.Text;
using EtlServicio.Configuracion;
using EtlServicio.Modelos;
using Microsoft.Extensions.Logging;

namespace EtlServicio.Servicios;

public class ServicioReporteCalidadDatos
{
    private readonly ILogger<ServicioReporteCalidadDatos> _logger;
    private readonly string _rutaReporte;

    public ServicioReporteCalidadDatos(
        ILogger<ServicioReporteCalidadDatos> logger,
        ConfiguracionEtl config)
    {
        _logger = logger;

        // Deriva el directorio raíz del proyecto desde la ruta de los CSV
        // config.RutaArchivosCSV = "../../datos/crudos"  →  ../../  = raíz del proyecto
        var dirProyecto = Path.GetFullPath(Path.Combine(config.RutaArchivosCSV, "../.."));
        _rutaReporte = Path.Combine(dirProyecto, "reportes", "reporte_calidad_datos.md");
    }

    public async Task GenerarReporteAsync(ResultadoTransformacion resultado)
    {
        var sb   = new StringBuilder();
        var ahora = DateTime.Now;

        sb.AppendLine("# Reporte de Calidad de Datos — Transformación ETL");
        sb.AppendLine();
        sb.AppendLine($"**Generado:** {ahora:yyyy-MM-dd HH:mm:ss}  ");
        sb.AppendLine($"**Proceso:** ETL-Pipeline-Principal  ");
        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine();

        // CLIENTES 
        var c = resultado.EstadisticasClientes;
        sb.AppendLine("## 1. Clientes");
        sb.AppendLine();
        sb.AppendLine("| Métrica | Valor |");
        sb.AppendLine("|---------|------:|");
        sb.AppendLine($"| 1. Total recibidos | {c.TotalRecibidos:N0} |");
        sb.AppendLine($"| 2. Válidos | {c.Validos:N0} |");
        sb.AppendLine($"| 3. Rechazados | {c.RechazadosTotal:N0} |");
        sb.AppendLine($"| 4. Duplicados (incluidos en rechazados) | {c.Duplicados:N0} |");
        sb.AppendLine();

        // PRODUCTOS 
        var p = resultado.EstadisticasProductos;
        sb.AppendLine("## 2. Productos");
        sb.AppendLine();
        sb.AppendLine("| Métrica | Valor |");
        sb.AppendLine("|---------|------:|");
        sb.AppendLine($"| 5. Total recibidos | {p.TotalRecibidos:N0} |");
        sb.AppendLine($"| 6. Válidos | {p.Validos:N0} |");
        sb.AppendLine($"| 7. Rechazados | {p.RechazadosTotal:N0} |");
        sb.AppendLine($"| 8. Duplicados (incluidos en rechazados) | {p.Duplicados:N0} |");
        sb.AppendLine();

        //  ÓRDENES 
        var o = resultado.EstadisticasOrdenes;
        sb.AppendLine("## 3. Órdenes");
        sb.AppendLine();
        sb.AppendLine("| Métrica | Valor |");
        sb.AppendLine("|---------|------:|");
        sb.AppendLine($"| 9.  Total recibidas | {o.TotalRecibidos:N0} |");
        sb.AppendLine($"| 10. Válidas | {o.Validos:N0} |");
        sb.AppendLine($"| 11. Rechazadas por cliente inexistente | {o.RechazadosPorClienteInexistente:N0} |");
        sb.AppendLine($"| 12. Rechazadas por fecha inválida | {o.RechazadosPorFechaInvalida:N0} |");
        sb.AppendLine($"|     Rechazadas por duplicado | {o.Duplicados:N0} |");
        sb.AppendLine($"|     **Total rechazadas** | **{o.RechazadosTotal:N0}** |");
        sb.AppendLine();

        // DETALLES DE ORDEN
        var d = resultado.EstadisticasDetalles;
        sb.AppendLine("## 4. Detalles de Orden");
        sb.AppendLine();
        sb.AppendLine("| Métrica | Valor |");
        sb.AppendLine("|---------|------:|");
        sb.AppendLine($"| 13. Total recibidos | {d.TotalRecibidos:N0} |");
        sb.AppendLine($"| 14. Válidos | {d.Validos:N0} |");
        sb.AppendLine($"| 15. Rechazados por orden inexistente | {d.RechazadosPorOrdenInexistente:N0} |");
        sb.AppendLine($"| 16. Rechazados por producto inexistente | {d.RechazadosPorProductoInexistente:N0} |");
        sb.AppendLine($"| 17. Rechazados por cantidad inválida | {d.RechazadosPorCantidadInvalida:N0} |");
        sb.AppendLine($"|     **Total rechazados** | **{d.RechazadosTotal:N0}** |");
        sb.AppendLine();

        //  DIFERENCIAS DE PRECIO 
        sb.AppendLine("## 5. Diferencias de Precio (CSV vs Catálogo)");
        sb.AppendLine();
        sb.AppendLine("| Métrica | Valor |");
        sb.AppendLine("|---|---:|");
        sb.AppendLine($"| Detalles con diferencia entre TotalPrice (CSV) y Total recalculado | {d.DiferenciasPrecio:N0} |");
        sb.AppendLine();
        sb.AppendLine("> **Regla aplicada:** El campo `TotalPrice` del CSV es **ignorado**.");
        sb.AppendLine("> El Total final se calcula siempre como:");
        sb.AppendLine(">");
        sb.AppendLine("> **Total = Cantidad × Precio del catálogo (`dim_productos`)**");
        sb.AppendLine();

        //  EJEMPLOS DE ERRORES 
        sb.AppendLine("## 6. Ejemplos de Errores Encontrados");
        sb.AppendLine();
        sb.AppendLine("19\\. Hasta 5 ejemplos por entidad registrados durante la transformación:");
        sb.AppendLine();

        AppendEjemplos(sb, "Clientes",          c.EjemplosErrores);
        AppendEjemplos(sb, "Productos",          p.EjemplosErrores);
        AppendEjemplos(sb, "Órdenes",            o.EjemplosErrores);
        AppendEjemplos(sb, "Detalles de Orden",  d.EjemplosErrores);

        // RESUMEN GLOBAL 
        int totalRecibidos = c.TotalRecibidos + p.TotalRecibidos + o.TotalRecibidos + d.TotalRecibidos;
        int totalValidos   = c.Validos        + p.Validos        + o.Validos        + d.Validos;
        int totalRechazados = totalRecibidos - totalValidos;
        double pctCalidad  = totalRecibidos > 0
            ? (totalValidos * 100.0 / totalRecibidos)
            : 0;

        sb.AppendLine("---");
        sb.AppendLine();
        sb.AppendLine("## Resumen Global");
        sb.AppendLine();
        sb.AppendLine("| Total recibidos | Total válidos | Total rechazados | Tasa de calidad |");
        sb.AppendLine("|----------------:|--------------:|-----------------:|----------------:|");
        sb.AppendLine($"| {totalRecibidos:N0} | {totalValidos:N0} | {totalRechazados:N0} | {pctCalidad:F1}% |");
        sb.AppendLine();

        // Escribir archivo
        Directory.CreateDirectory(Path.GetDirectoryName(_rutaReporte)!);
        await File.WriteAllTextAsync(_rutaReporte, sb.ToString(), Encoding.UTF8);

        _logger.LogInformation("Reporte de calidad de datos generado: {Ruta}", _rutaReporte);
    }

    private static void AppendEjemplos(StringBuilder sb, string entidad, List<string> ejemplos)
    {
        sb.AppendLine($"### {entidad}");
        if (ejemplos.Count == 0)
        {
            sb.AppendLine("Sin errores registrados.");
        }
        else
        {
            foreach (var e in ejemplos)
                sb.AppendLine($"- {e}");
        }
        sb.AppendLine();
    }
}
