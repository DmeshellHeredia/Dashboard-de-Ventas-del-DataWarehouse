using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;
using EtlServicio.Mapeos;
using EtlServicio.Modelos.Staging;
using Microsoft.Extensions.Logging;

namespace EtlServicio.Servicios;

public class LectorCsv : ILectorFuente
{
    private readonly ILogger<LectorCsv> _logger;
    private readonly CsvConfiguration   _config;

    public LectorCsv(ILogger<LectorCsv> logger)
    {
        _logger = logger;
        _config = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            HasHeaderRecord  = true,
            MissingFieldFound = null,
            BadDataFound      = null,
        };
    }

    public List<ClienteStaging> LeerClientes(string ruta)
    {
        _logger.LogInformation("Leyendo clientes desde {Archivo}", ruta);
        return LeerArchivo<ClienteStaging, MapeoCliente>(ruta);
    }

    public List<ProductoStaging> LeerProductos(string ruta)
    {
        _logger.LogInformation("Leyendo productos desde {Archivo}", ruta);
        return LeerArchivo<ProductoStaging, MapeoProducto>(ruta);
    }

    public List<OrdenStaging> LeerOrdenes(string ruta)
    {
        _logger.LogInformation("Leyendo órdenes desde {Archivo}", ruta);
        return LeerArchivo<OrdenStaging, MapeoOrden>(ruta);
    }

    public List<DetalleOrdenStaging> LeerDetalleOrdenes(string ruta)
    {
        _logger.LogInformation("Leyendo detalle de órdenes desde {Archivo}", ruta);
        return LeerArchivo<DetalleOrdenStaging, MapeoDetalleOrden>(ruta);
    }

    private List<T> LeerArchivo<T, TMap>(string ruta)
        where TMap : ClassMap<T>
    {
        var registros = new List<T>();

        // Validaciones previas: ruta requerida y archivo existente.
        if (string.IsNullOrWhiteSpace(ruta))
        {
            _logger.LogError("La ruta del archivo CSV es requerida.");
            return registros;
        }

        if (!File.Exists(ruta))
        {
            _logger.LogError("No se encontró el archivo CSV especificado: {Archivo}", ruta);
            return registros;
        }

        try
        {
            using var lector = new StreamReader(ruta);
            using var csv    = new CsvReader(lector, _config);
            csv.Context.RegisterClassMap<TMap>();

            int linea = 1;
            while (csv.Read())
            {
                linea++;
                try
                {
                    registros.Add(csv.GetRecord<T>()!);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning("Error en línea {Linea} de {Archivo}: {Error}", linea, ruta, ex.Message);
                }
            }

            if (registros.Count == 0)
                _logger.LogWarning("El archivo {Archivo} no contiene datos (0 registros).", Path.GetFileName(ruta));
            else
                _logger.LogInformation("Leídos {Total} registros de {Archivo}", registros.Count, Path.GetFileName(ruta));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No se pudo leer el archivo {Archivo}", ruta);
        }

        return registros;
    }
}
