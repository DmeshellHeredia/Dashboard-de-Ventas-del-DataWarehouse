using System.Globalization;
using EtlServicio.Modelos;
using EtlServicio.Modelos.Analitico;
using EtlServicio.Modelos.Staging;
using Microsoft.Extensions.Logging;

namespace EtlServicio.Servicios;

public class TransformadorDatos
{
    private readonly ILogger<TransformadorDatos> _logger;

    private static readonly string[] _formatosFecha =
    [
        "yyyy-MM-dd",
        "yyyy-MM-ddTHH:mm:ss",
        "yyyy-MM-dd HH:mm:ss",
        "dd/MM/yyyy",
        "MM/dd/yyyy",
        "d/M/yyyy",
        "M/d/yyyy",
    ];

    public TransformadorDatos(ILogger<TransformadorDatos> logger)
    {
        _logger = logger;
    }

    public (List<Cliente>, EstadisticasTransformacion) TransformarClientes(List<ClienteStaging> staging)
    {
        var stats = new EstadisticasTransformacion
        {
            Entidad        = "Clientes",
            TotalRecibidos = staging.Count,
        };

        var vistos    = new HashSet<int>();
        var resultado = new List<Cliente>();

        foreach (var s in staging)
        {
            if (s.ClienteId <= 0)
            {
                stats.AgregarEjemplo($"ID inválido: ClienteId={s.ClienteId}");
                continue;
            }
            if (string.IsNullOrWhiteSpace(s.Nombre))
            {
                stats.AgregarEjemplo($"Nombre vacío: ClienteId={s.ClienteId}");
                continue;
            }
            if (string.IsNullOrWhiteSpace(s.Apellido))
            {
                stats.AgregarEjemplo($"Apellido vacío: ClienteId={s.ClienteId}");
                continue;
            }
            if (!vistos.Add(s.ClienteId))
            {
                stats.Duplicados++;
                stats.AgregarEjemplo($"ID duplicado: ClienteId={s.ClienteId}");
                continue;
            }

            resultado.Add(new Cliente
            {
                ClienteId = s.ClienteId,
                Nombre    = s.Nombre.Trim(),
                Apellido  = s.Apellido.Trim(),
                Correo    = s.Correo?.Trim().ToLowerInvariant() ?? string.Empty,
                Telefono  = s.Telefono?.Trim() ?? string.Empty,
                Ciudad    = s.Ciudad?.Trim() ?? string.Empty,
                Pais      = s.Pais?.Trim() ?? string.Empty,
            });
        }

        stats.Validos = resultado.Count;
        _logger.LogInformation("Clientes: {V} válidos, {R} rechazados (dupl: {D}) de {T}",
            stats.Validos, stats.RechazadosTotal, stats.Duplicados, stats.TotalRecibidos);
        return (resultado, stats);
    }

    public (List<Producto>, EstadisticasTransformacion) TransformarProductos(List<ProductoStaging> staging)
    {
        var stats = new EstadisticasTransformacion
        {
            Entidad        = "Productos",
            TotalRecibidos = staging.Count,
        };

        var vistos    = new HashSet<int>();
        var resultado = new List<Producto>();

        foreach (var s in staging)
        {
            if (s.ProductoId <= 0)
            {
                stats.AgregarEjemplo($"ID inválido: ProductoId={s.ProductoId}");
                continue;
            }
            if (string.IsNullOrWhiteSpace(s.NombreProducto))
            {
                stats.AgregarEjemplo($"Nombre vacío: ProductoId={s.ProductoId}");
                continue;
            }
            if (s.Precio < 0)
            {
                stats.AgregarEjemplo($"Precio negativo: ProductoId={s.ProductoId}, Precio={s.Precio}");
                continue;
            }
            if (!vistos.Add(s.ProductoId))
            {
                stats.Duplicados++;
                stats.AgregarEjemplo($"ID duplicado: ProductoId={s.ProductoId}");
                continue;
            }

            resultado.Add(new Producto
            {
                ProductoId     = s.ProductoId,
                NombreProducto = s.NombreProducto.Trim(),
                Categoria      = string.IsNullOrWhiteSpace(s.Categoria) ? "Sin categoría" : s.Categoria.Trim(),
                Precio         = s.Precio,
                Existencias    = Math.Max(0, s.Existencias),
            });
        }

        stats.Validos = resultado.Count;
        _logger.LogInformation("Productos: {V} válidos, {R} rechazados (dupl: {D}) de {T}",
            stats.Validos, stats.RechazadosTotal, stats.Duplicados, stats.TotalRecibidos);
        return (resultado, stats);
    }

    public (List<Orden>, EstadisticasTransformacion) TransformarOrdenes(
        List<OrdenStaging> staging, HashSet<int> clientesValidos)
    {
        var stats = new EstadisticasTransformacion
        {
            Entidad        = "Órdenes",
            TotalRecibidos = staging.Count,
        };

        var vistos    = new HashSet<int>();
        var resultado = new List<Orden>();

        foreach (var s in staging)
        {
            if (s.OrdenId <= 0)
            {
                stats.AgregarEjemplo($"ID inválido: OrdenId={s.OrdenId}");
                continue;
            }
            if (!clientesValidos.Contains(s.ClienteId))
            {
                stats.RechazadosPorClienteInexistente++;
                stats.AgregarEjemplo($"Cliente inexistente: OrdenId={s.OrdenId}, ClienteId={s.ClienteId}");
                continue;
            }
            if (!DateTime.TryParseExact(s.FechaOrden?.Trim(), _formatosFecha,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha))
            {
                stats.RechazadosPorFechaInvalida++;
                stats.AgregarEjemplo($"Fecha inválida: OrdenId={s.OrdenId}, Fecha='{s.FechaOrden}'");
                continue;
            }
            if (!vistos.Add(s.OrdenId))
            {
                stats.Duplicados++;
                stats.AgregarEjemplo($"ID duplicado: OrdenId={s.OrdenId}");
                continue;
            }

            resultado.Add(new Orden
            {
                OrdenId    = s.OrdenId,
                ClienteId  = s.ClienteId,
                FechaOrden = fecha.Date,
                Estado     = string.IsNullOrWhiteSpace(s.Estado) ? "Desconocido" : s.Estado.Trim(),
            });
        }

        stats.Validos = resultado.Count;
        _logger.LogInformation(
            "Órdenes: {V} válidas, {R} rechazadas (cliInex:{C}, fechaInv:{F}, dupl:{D}) de {T}",
            stats.Validos, stats.RechazadosTotal,
            stats.RechazadosPorClienteInexistente, stats.RechazadosPorFechaInvalida,
            stats.Duplicados, stats.TotalRecibidos);
        return (resultado, stats);
    }

    public (List<DetalleOrden>, EstadisticasTransformacion) TransformarDetalleOrdenes(
        List<DetalleOrdenStaging> staging,
        HashSet<int>              ordenesValidas,
        Dictionary<int, decimal>  preciosPorProducto)
    {
        var stats = new EstadisticasTransformacion
        {
            Entidad        = "Detalles de Orden",
            TotalRecibidos = staging.Count,
        };

        var resultado = new List<DetalleOrden>();

        foreach (var s in staging)
        {
            if (!ordenesValidas.Contains(s.OrdenId))
            {
                stats.RechazadosPorOrdenInexistente++;
                stats.AgregarEjemplo($"Orden inexistente: OrdenId={s.OrdenId}, ProductoId={s.ProductoId}");
                continue;
            }
            if (!preciosPorProducto.TryGetValue(s.ProductoId, out var precio))
            {
                stats.RechazadosPorProductoInexistente++;
                stats.AgregarEjemplo($"Producto inexistente: OrdenId={s.OrdenId}, ProductoId={s.ProductoId}");
                continue;
            }
            if (s.Cantidad <= 0)
            {
                stats.RechazadosPorCantidadInvalida++;
                stats.AgregarEjemplo($"Cantidad inválida: OrdenId={s.OrdenId}, ProductoId={s.ProductoId}, Cantidad={s.Cantidad}");
                continue;
            }

            // Total = Cantidad × Precio del catálogo (TotalPrice del CSV es ignorado)
            decimal totalRecalculado = s.Cantidad * precio;

            if (Math.Abs(s.PrecioTotalCsv - totalRecalculado) > 0.01m)
            {
                stats.DiferenciasPrecio++;
                stats.AgregarEjemplo(
                    $"Diferencia precio: OrdenId={s.OrdenId}, ProductoId={s.ProductoId}, " +
                    $"CSV=${s.PrecioTotalCsv:F2} vs Catálogo=${totalRecalculado:F2}");
            }

            resultado.Add(new DetalleOrden
            {
                OrdenId    = s.OrdenId,
                ProductoId = s.ProductoId,
                Cantidad   = s.Cantidad,
                PrecioUnit = precio,
                Total      = totalRecalculado,
            });
        }

        stats.Validos = resultado.Count;
        _logger.LogInformation(
            "Detalles: {V} válidos, {R} rechazados (ordInex:{O}, prodInex:{P}, cantInv:{C}) de {T}. Dif. precio: {D}",
            stats.Validos, stats.RechazadosTotal,
            stats.RechazadosPorOrdenInexistente, stats.RechazadosPorProductoInexistente,
            stats.RechazadosPorCantidadInvalida, stats.TotalRecibidos,
            stats.DiferenciasPrecio);
        return (resultado, stats);
    }
}
