using EtlServicio.Modelos.Staging;
using EtlServicio.Servicios;
using Microsoft.Extensions.Logging.Abstractions;

namespace EtlServicio.Tests;

public class TransformarOrdenesTests
{
    private static TransformadorDatos CrearTransformador() =>
        new(NullLogger<TransformadorDatos>.Instance);

    [Fact]
    public void OrdenValida_EsAceptada()
    {
        var transformador = CrearTransformador();
        var clientesValidos = new HashSet<int> { 1 };
        var staging = new List<OrdenStaging>
        {
            new() { OrdenId = 100, ClienteId = 1, FechaOrden = "2024-03-15", Estado = "Shipped" }
        };

        var (ordenes, stats) = transformador.TransformarOrdenes(staging, clientesValidos);

        Assert.Single(ordenes);
        Assert.Equal(1, stats.Validos);
        Assert.Equal(0, stats.RechazadosTotal);
    }

    [Fact]
    public void ClienteInexistente_EsRechazado()
    {
        var transformador = CrearTransformador();
        var clientesValidos = new HashSet<int> { 999 };
        var staging = new List<OrdenStaging>
        {
            new() { OrdenId = 100, ClienteId = 1, FechaOrden = "2024-03-15", Estado = "Shipped" }
        };

        var (ordenes, stats) = transformador.TransformarOrdenes(staging, clientesValidos);

        Assert.Empty(ordenes);
        Assert.Equal(1, stats.RechazadosPorClienteInexistente);
    }

    [Fact]
    public void FechaInvalida_EsRechazada()
    {
        var transformador = CrearTransformador();
        var clientesValidos = new HashSet<int> { 1 };
        var staging = new List<OrdenStaging>
        {
            new() { OrdenId = 100, ClienteId = 1, FechaOrden = "no-es-fecha", Estado = "Shipped" }
        };

        var (ordenes, stats) = transformador.TransformarOrdenes(staging, clientesValidos);

        Assert.Empty(ordenes);
        Assert.Equal(1, stats.RechazadosPorFechaInvalida);
    }

    [Fact]
    public void FechaConFormatoAlternativo_EsAceptada()
    {
        var transformador = CrearTransformador();
        var clientesValidos = new HashSet<int> { 1 };
        var staging = new List<OrdenStaging>
        {
            new() { OrdenId = 100, ClienteId = 1, FechaOrden = "15/03/2024", Estado = "Delivered" }
        };

        var (ordenes, stats) = transformador.TransformarOrdenes(staging, clientesValidos);

        Assert.Single(ordenes);
        Assert.Equal(new DateTime(2024, 3, 15), ordenes[0].FechaOrden);
    }

    [Fact]
    public void OrdenDuplicada_EsRechazadaComoDuplicado()
    {
        var transformador = CrearTransformador();
        var clientesValidos = new HashSet<int> { 1 };
        var staging = new List<OrdenStaging>
        {
            new() { OrdenId = 100, ClienteId = 1, FechaOrden = "2024-03-15", Estado = "Shipped" },
            new() { OrdenId = 100, ClienteId = 1, FechaOrden = "2024-03-15", Estado = "Delivered" },
        };

        var (ordenes, stats) = transformador.TransformarOrdenes(staging, clientesValidos);

        Assert.Single(ordenes);
        Assert.Equal(1, stats.Duplicados);
    }

    [Fact]
    public void EstadoVacio_AsignaEstadoDesconocido()
    {
        var transformador = CrearTransformador();
        var clientesValidos = new HashSet<int> { 1 };
        var staging = new List<OrdenStaging>
        {
            new() { OrdenId = 100, ClienteId = 1, FechaOrden = "2024-03-15", Estado = "   " }
        };

        var (ordenes, _) = transformador.TransformarOrdenes(staging, clientesValidos);

        Assert.Equal("Desconocido", ordenes[0].Estado);
    }

    [Fact]
    public void IdNegativo_EsRechazado()
    {
        var transformador = CrearTransformador();
        var clientesValidos = new HashSet<int> { 1 };
        var staging = new List<OrdenStaging>
        {
            new() { OrdenId = -1, ClienteId = 1, FechaOrden = "2024-03-15", Estado = "Shipped" }
        };

        var (ordenes, stats) = transformador.TransformarOrdenes(staging, clientesValidos);

        Assert.Empty(ordenes);
        Assert.Equal(1, stats.RechazadosTotal);
    }

    [Fact]
    public void FechaFormato_ddMMaaaa_EsAceptadaIndependienteDeCultura()
    {
        // "20/01/2024" — día 20, mes 1: imposible como MM/dd → siempre dd/MM
        var transformador = CrearTransformador();
        var clientesValidos = new HashSet<int> { 1 };
        var staging = new List<OrdenStaging>
        {
            new() { OrdenId = 200, ClienteId = 1, FechaOrden = "20/01/2024", Estado = "Shipped" }
        };

        var (ordenes, _) = transformador.TransformarOrdenes(staging, clientesValidos);

        Assert.Single(ordenes);
        Assert.Equal(new DateTime(2024, 1, 20), ordenes[0].FechaOrden);
    }

    [Fact]
    public void FechaOrden_SeAlmacenaSoloLaFechaSinHora()
    {
        var transformador = CrearTransformador();
        var clientesValidos = new HashSet<int> { 1 };
        var staging = new List<OrdenStaging>
        {
            new() { OrdenId = 100, ClienteId = 1, FechaOrden = "2024-03-15T14:30:00", Estado = "Shipped" }
        };

        var (ordenes, _) = transformador.TransformarOrdenes(staging, clientesValidos);

        Assert.Equal(new DateTime(2024, 3, 15), ordenes[0].FechaOrden);
        Assert.Equal(TimeSpan.Zero, ordenes[0].FechaOrden.TimeOfDay);
    }
}
