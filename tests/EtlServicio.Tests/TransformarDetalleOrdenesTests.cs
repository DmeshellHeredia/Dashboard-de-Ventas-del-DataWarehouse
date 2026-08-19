using EtlServicio.Modelos.Staging;
using EtlServicio.Servicios;
using Microsoft.Extensions.Logging.Abstractions;

namespace EtlServicio.Tests;

public class TransformarDetalleOrdenesTests
{
    private static TransformadorDatos CrearTransformador() =>
        new(NullLogger<TransformadorDatos>.Instance);

    [Fact]
    public void DetalleValido_EsAceptado()
    {
        var transformador = CrearTransformador();
        var ordenesValidas    = new HashSet<int> { 100 };
        var preciosPorProducto = new Dictionary<int, decimal> { [10] = 50m };
        var staging = new List<DetalleOrdenStaging>
        {
            new() { OrdenId = 100, ProductoId = 10, Cantidad = 3, PrecioTotalCsv = 150m }
        };

        var (detalles, stats) = transformador.TransformarDetalleOrdenes(staging, ordenesValidas, preciosPorProducto);

        Assert.Single(detalles);
        Assert.Equal(1, stats.Validos);
    }

    [Fact]
    public void Total_SeRecalculaConPrecioCatalogo_NoConCsv()
    {
        var transformador = CrearTransformador();
        var ordenesValidas    = new HashSet<int> { 100 };
        var preciosPorProducto = new Dictionary<int, decimal> { [10] = 50m };
        var staging = new List<DetalleOrdenStaging>
        {
            // El CSV dice 999, pero el catálogo dice 50 × 3 = 150
            new() { OrdenId = 100, ProductoId = 10, Cantidad = 3, PrecioTotalCsv = 999m }
        };

        var (detalles, _) = transformador.TransformarDetalleOrdenes(staging, ordenesValidas, preciosPorProducto);

        Assert.Equal(150m, detalles[0].Total);
        Assert.Equal(50m,  detalles[0].PrecioUnit);
    }

    [Fact]
    public void DiferenciaCon_Csv_EsRegistrada_PeroRegistroEsCargado()
    {
        var transformador = CrearTransformador();
        var ordenesValidas    = new HashSet<int> { 100 };
        var preciosPorProducto = new Dictionary<int, decimal> { [10] = 50m };
        var staging = new List<DetalleOrdenStaging>
        {
            new() { OrdenId = 100, ProductoId = 10, Cantidad = 2, PrecioTotalCsv = 80m } // catálogo = 100
        };

        var (detalles, stats) = transformador.TransformarDetalleOrdenes(staging, ordenesValidas, preciosPorProducto);

        Assert.Single(detalles);         // el registro sí se carga
        Assert.Equal(1, stats.DiferenciasPrecio);
    }

    [Fact]
    public void SinDiferencia_Csv_NoCuentaDiferencia()
    {
        var transformador = CrearTransformador();
        var ordenesValidas    = new HashSet<int> { 100 };
        var preciosPorProducto = new Dictionary<int, decimal> { [10] = 50m };
        var staging = new List<DetalleOrdenStaging>
        {
            new() { OrdenId = 100, ProductoId = 10, Cantidad = 2, PrecioTotalCsv = 100m } // coincide con catálogo
        };

        var (_, stats) = transformador.TransformarDetalleOrdenes(staging, ordenesValidas, preciosPorProducto);

        Assert.Equal(0, stats.DiferenciasPrecio);
    }

    [Fact]
    public void OrdenInexistente_EsRechazada()
    {
        var transformador = CrearTransformador();
        var ordenesValidas    = new HashSet<int> { 999 };
        var preciosPorProducto = new Dictionary<int, decimal> { [10] = 50m };
        var staging = new List<DetalleOrdenStaging>
        {
            new() { OrdenId = 100, ProductoId = 10, Cantidad = 2, PrecioTotalCsv = 100m }
        };

        var (detalles, stats) = transformador.TransformarDetalleOrdenes(staging, ordenesValidas, preciosPorProducto);

        Assert.Empty(detalles);
        Assert.Equal(1, stats.RechazadosPorOrdenInexistente);
    }

    [Fact]
    public void ProductoInexistente_EsRechazado()
    {
        var transformador = CrearTransformador();
        var ordenesValidas    = new HashSet<int> { 100 };
        var preciosPorProducto = new Dictionary<int, decimal> { [999] = 50m };
        var staging = new List<DetalleOrdenStaging>
        {
            new() { OrdenId = 100, ProductoId = 10, Cantidad = 2, PrecioTotalCsv = 100m }
        };

        var (detalles, stats) = transformador.TransformarDetalleOrdenes(staging, ordenesValidas, preciosPorProducto);

        Assert.Empty(detalles);
        Assert.Equal(1, stats.RechazadosPorProductoInexistente);
    }

    [Fact]
    public void CantidadCero_EsRechazada()
    {
        var transformador = CrearTransformador();
        var ordenesValidas    = new HashSet<int> { 100 };
        var preciosPorProducto = new Dictionary<int, decimal> { [10] = 50m };
        var staging = new List<DetalleOrdenStaging>
        {
            new() { OrdenId = 100, ProductoId = 10, Cantidad = 0, PrecioTotalCsv = 0m }
        };

        var (detalles, stats) = transformador.TransformarDetalleOrdenes(staging, ordenesValidas, preciosPorProducto);

        Assert.Empty(detalles);
        Assert.Equal(1, stats.RechazadosPorCantidadInvalida);
    }

    [Fact]
    public void CantidadNegativa_EsRechazada()
    {
        var transformador = CrearTransformador();
        var ordenesValidas    = new HashSet<int> { 100 };
        var preciosPorProducto = new Dictionary<int, decimal> { [10] = 50m };
        var staging = new List<DetalleOrdenStaging>
        {
            new() { OrdenId = 100, ProductoId = 10, Cantidad = -5, PrecioTotalCsv = 100m }
        };

        var (detalles, stats) = transformador.TransformarDetalleOrdenes(staging, ordenesValidas, preciosPorProducto);

        Assert.Empty(detalles);
        Assert.Equal(1, stats.RechazadosPorCantidadInvalida);
    }

    [Fact]
    public void MultipleDetalles_ContadoresReflejanCadaTipoDeRechazo()
    {
        var transformador = CrearTransformador();
        var ordenesValidas    = new HashSet<int> { 100 };
        var preciosPorProducto = new Dictionary<int, decimal> { [10] = 25m };
        var staging = new List<DetalleOrdenStaging>
        {
            new() { OrdenId = 100, ProductoId = 10, Cantidad = 2, PrecioTotalCsv = 50m }, // válido
            new() { OrdenId = 200, ProductoId = 10, Cantidad = 1, PrecioTotalCsv = 25m }, // orden inexistente
            new() { OrdenId = 100, ProductoId = 99, Cantidad = 1, PrecioTotalCsv = 25m }, // producto inexistente
            new() { OrdenId = 100, ProductoId = 10, Cantidad = 0, PrecioTotalCsv = 0m  }, // cantidad inválida
        };

        var (detalles, stats) = transformador.TransformarDetalleOrdenes(staging, ordenesValidas, preciosPorProducto);

        Assert.Single(detalles);
        Assert.Equal(1, stats.Validos);
        Assert.Equal(1, stats.RechazadosPorOrdenInexistente);
        Assert.Equal(1, stats.RechazadosPorProductoInexistente);
        Assert.Equal(1, stats.RechazadosPorCantidadInvalida);
    }
}
