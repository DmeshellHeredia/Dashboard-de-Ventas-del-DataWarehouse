using System.Diagnostics;
using System.Text;
using EtlServicio.Configuracion;
using EtlServicio.Modelos.Staging;
using Microsoft.Extensions.Logging;

namespace EtlServicio.Servicios;

/// Prueba de rendimiento de alcance STAGING SOLAMENTE.
/// Genera N clientes sintéticos y mide únicamente la carga a stg_clientes.
/// Para el pipeline end-to-end completo usar PruebaRendimientoCompleta (Modo = "Completa").
public class PruebaRendimientoStaging
{
    private readonly ILogger<PruebaRendimientoStaging> _logger;
    private readonly CargadorStaging                   _staging;
    private readonly ConfiguracionEtl                  _config;
    private readonly ConfiguracionPruebaRendimiento    _configPrueba;

    public PruebaRendimientoStaging(
        ILogger<PruebaRendimientoStaging> logger,
        CargadorStaging                staging,
        ConfiguracionEtl               config,
        ConfiguracionPruebaRendimiento configPrueba)
    {
        _logger       = logger;
        _staging      = staging;
        _config       = config;
        _configPrueba = configPrueba;
    }

    public async Task<ResultadoPrueba> EjecutarAsync()
    {
        int objetivo = _configPrueba.CantidadObjetivoRegistros;
        var metaMax  = TimeSpan.FromMinutes(5);

        _logger.LogInformation(
            "=== INICIO PRUEBA DE RENDIMIENTO ({N:N0} registros objetivo) ===", objetivo);
        _logger.LogInformation(
            "AVISO: Se usarán datos sintéticos. Los CSV reales NO serán tocados.");

        // Generar datos sintéticos — nunca lee ni modifica los CSV reales
        var swTotal  = Stopwatch.StartNew();
        var clientes = GenerarClientes(objetivo);

        _logger.LogInformation(
            "Generados {N:N0} registros sintéticos en memoria en {T:F2}s",
            objetivo, swTotal.Elapsed.TotalSeconds);

        // Limpiar staging antes de la prueba para no mezclar datos reales con sintéticos
        await _staging.LimpiarStagingAsync();

        // Medir exclusivamente el tiempo de carga a staging
        var swCarga = Stopwatch.StartNew();
        int insertados = await _staging.CargarClientesAsync(clientes);
        swCarga.Stop();
        swTotal.Stop();

        var resultado = new ResultadoPrueba
        {
            FechaEjecucion      = DateTime.Now,
            TotalRegistros      = objetivo,
            RegistrosInsertados = insertados,
            TiempoTotal         = swTotal.Elapsed,
            TiempoCarga         = swCarga.Elapsed,
            CumpleMeta          = swTotal.Elapsed < metaMax,
            RegistrosPorSegundo = swCarga.Elapsed.TotalSeconds > 0
                                  ? (int)(insertados / swCarga.Elapsed.TotalSeconds)
                                  : 0,
            TamanioLote         = _config.TamanioLote,
            SoloProbarStaging   = _configPrueba.SoloProbarStaging,
        };

        _logger.LogInformation(
            "=== RESULTADO: {N:N0} reg. | Total: {T:F2}s | Carga: {TC:F2}s | {RPS:N0} reg/s | {Meta} ===",
            resultado.RegistrosInsertados,
            resultado.TiempoTotal.TotalSeconds,
            resultado.TiempoCarga.TotalSeconds,
            resultado.RegistrosPorSegundo,
            resultado.CumpleMeta ? "APROBADO ✓" : "FALLIDO ✗");

        await GenerarReporteAsync(resultado);
        return resultado;
    }

    private async Task GenerarReporteAsync(ResultadoPrueba r)
    {
        var dirProyecto = Path.GetFullPath(Path.Combine(_config.RutaArchivosCSV, "../.."));
        var ruta = Path.Combine(dirProyecto, "reportes", "reporte_prueba_rendimiento_staging.md");
        Directory.CreateDirectory(Path.GetDirectoryName(ruta)!);

        var sb = new StringBuilder();

        sb.AppendLine("# Reporte de Prueba de Rendimiento — Modo Staging (solo inserción)");
        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine();

        //  CONFIGURACIÓN 
        sb.AppendLine("## Configuración de la Prueba");
        sb.AppendLine();
        sb.AppendLine("| Parámetro | Valor |");
        sb.AppendLine("|-----------|-------|");
        sb.AppendLine($"| 1. Fecha de ejecución | {r.FechaEjecucion:yyyy-MM-dd HH:mm:ss} |");
        sb.AppendLine($"| 2. Cantidad objetivo de registros | {r.TotalRegistros:N0} |");
        sb.AppendLine($"| 7. Tamaño de lote utilizado | {r.TamanioLote:N0} registros/lote |");
        sb.AppendLine($"|    Alcance de la prueba | {(r.SoloProbarStaging ? "Solo carga a staging" : "Pipeline completo")} |");
        sb.AppendLine($"|    Tipo de datos | Sintéticos (CSV reales no modificados) |");
        sb.AppendLine();

        //  RESULTADOS 
        sb.AppendLine("## Resultados");
        sb.AppendLine();
        sb.AppendLine("| Métrica | Valor |");
        sb.AppendLine("|---------|------:|");
        sb.AppendLine($"| 3. Registros insertados | {r.RegistrosInsertados:N0} |");
        sb.AppendLine($"| 4. Tiempo total (generación + carga) | {r.TiempoTotal.TotalSeconds:F2} s |");
        sb.AppendLine($"| 5. Tiempo de carga a staging | {r.TiempoCarga.TotalSeconds:F2} s |");
        sb.AppendLine($"| 6. Registros por segundo | {r.RegistrosPorSegundo:N0} reg/s |");
        sb.AppendLine($"|    Meta establecida | < 300 s (5 minutos) |");
        sb.AppendLine($"|    Resultado vs meta | {FormatearMargen(r)} |");
        sb.AppendLine();

        //  VEREDICTO 
        sb.AppendLine("## 8. Veredicto");
        sb.AppendLine();
        if (r.CumpleMeta)
        {
            double pct = (1.0 - r.TiempoTotal.TotalSeconds / 300.0) * 100.0;
            sb.AppendLine(
                $"> ✅ **CUMPLE LA META.** {r.RegistrosInsertados:N0} registros insertados en " +
                $"{r.TiempoTotal.TotalSeconds:F2} s — {pct:F1}% por debajo del límite de 300 s.");
        }
        else
        {
            double exceso = r.TiempoTotal.TotalSeconds - 300.0;
            sb.AppendLine(
                $"> ❌ **NO CUMPLE LA META.** El proceso tardó {r.TiempoTotal.TotalSeconds:F2} s " +
                $"({exceso:F2} s sobre el límite de 300 s).");
        }
        sb.AppendLine();

        //  OBSERVACIONES 
        sb.AppendLine("## 9. Observaciones");
        sb.AppendLine();

        int lotesUsados = (int)Math.Ceiling((double)r.TotalRegistros / r.TamanioLote);
        sb.AppendLine($"- Los registros insertados son **datos sintéticos generados en memoria**.");
        sb.AppendLine($"  Los archivos CSV en `datos/crudos/` **no fueron leídos ni modificados**.");
        sb.AppendLine($"- Se ejecutaron **{lotesUsados:N0} lotes** de {r.TamanioLote:N0} registros,");
        sb.AppendLine($"  cada uno dentro de una transacción independiente.");
        sb.AppendLine($"- La tabla `ventas_staging.stg_clientes` fue limpiada antes de la prueba.");
        sb.AppendLine($"  Al ejecutar el ETL normal, el staging se limpia automáticamente");
        sb.AppendLine($"  (`LimpiarStagingAlInicio: true`), por lo que no habrá datos mezclados.");

        if (!r.CumpleMeta)
        {
            sb.AppendLine($"- **Acciones sugeridas para mejorar rendimiento:**");
            sb.AppendLine($"  - Aumentar `TamanioLote` en `appsettings.json` (ej. 2000 o 5000).");
            sb.AppendLine($"  - Verificar conectividad de red con MySQL (latencia local vs remota).");
            sb.AppendLine($"  - Considerar agregar índices en las columnas de búsqueda frecuente.");
        }
        else
        {
            sb.AppendLine($"- Con lotes de {r.TamanioLote:N0} registros se obtuvo **{r.RegistrosPorSegundo:N0} reg/s**.");
            sb.AppendLine($"  El tamaño de lote es adecuado para el entorno actual.");
        }

        sb.AppendLine();
        sb.AppendLine("---");
        sb.AppendLine();
        sb.AppendLine("*Para volver al ETL normal: establecer `PruebaRendimiento:Habilitar = false`*");
        sb.AppendLine("*en `appsettings.json` y ejecutar `dotnet run` en `src/EtlServicio/`.*");

        await File.WriteAllTextAsync(ruta, sb.ToString(), Encoding.UTF8);
        _logger.LogInformation("Reporte de rendimiento generado: {Ruta}", ruta);
    }

    private static string FormatearMargen(ResultadoPrueba r)
    {
        double diff = 300.0 - r.TiempoTotal.TotalSeconds;
        return diff >= 0
            ? $"✅ {diff:F2} s de margen disponibles"
            : $"❌ {Math.Abs(diff):F2} s sobre el límite";
    }

    private static List<ClienteStaging> GenerarClientes(int cantidad)
    {
        var lista    = new List<ClienteStaging>(cantidad);
        var random   = new Random(42);
        var paises   = new[] { "México", "Argentina", "Colombia", "España", "Chile" };
        var ciudades = new[] { "Ciudad de México", "Buenos Aires", "Bogotá", "Madrid", "Santiago" };

        for (int i = 1; i <= cantidad; i++)
        {
            lista.Add(new ClienteStaging
            {
                ClienteId = i,
                Nombre    = $"Nombre{i}",
                Apellido  = $"Apellido{i}",
                Correo    = $"prueba{i}@sintetico.test",
                Telefono  = $"+52{random.Next(1_000_000_000, 1_999_999_999)}",
                Ciudad    = ciudades[random.Next(ciudades.Length)],
                Pais      = paises[random.Next(paises.Length)],
            });
        }
        return lista;
    }
}

public class ResultadoPrueba
{
    public DateTime FechaEjecucion      { get; set; }
    public int      TotalRegistros      { get; set; }
    public int      RegistrosInsertados { get; set; }
    public TimeSpan TiempoTotal         { get; set; }
    public TimeSpan TiempoCarga         { get; set; }
    public bool     CumpleMeta          { get; set; }
    public int      RegistrosPorSegundo { get; set; }
    public int      TamanioLote         { get; set; }
    public bool     SoloProbarStaging   { get; set; }
}
