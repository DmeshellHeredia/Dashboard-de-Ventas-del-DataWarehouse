using EtlServicio.Modelos.Staging;
using EtlServicio.Servicios;
using Microsoft.Extensions.Logging.Abstractions;

namespace EtlServicio.Tests;

public class TransformarProductosTests
{
    private static TransformadorDatos CrearTransformador() =>
        new(NullLogger<TransformadorDatos>.Instance);

    [Fact]
    public void ProductoValido_EsAceptado()
    {
        var transformador = CrearTransformador();
        var staging = new List<ProductoStaging>
        {
            new() { ProductoId = 10, NombreProducto = "Laptop", Categoria = "Electrónica", Precio = 999.99m, Existencias = 5 }
        };

        var (productos, stats) = transformador.TransformarProductos(staging);

        Assert.Single(productos);
        Assert.Equal(1, stats.Validos);
        Assert.Equal(0, stats.RechazadosTotal);
    }

    [Fact]
    public void IdNegativo_EsRechazado()
    {
        var transformador = CrearTransformador();
        var staging = new List<ProductoStaging>
        {
            new() { ProductoId = -5, NombreProducto = "Laptop", Precio = 100m }
        };

        var (productos, stats) = transformador.TransformarProductos(staging);

        Assert.Empty(productos);
        Assert.Equal(1, stats.RechazadosTotal);
    }

    [Fact]
    public void NombreVacio_EsRechazado()
    {
        var transformador = CrearTransformador();
        var staging = new List<ProductoStaging>
        {
            new() { ProductoId = 1, NombreProducto = "  ", Precio = 100m }
        };

        var (productos, stats) = transformador.TransformarProductos(staging);

        Assert.Empty(productos);
        Assert.Equal(1, stats.RechazadosTotal);
    }

    [Fact]
    public void PrecioNegativo_EsRechazado()
    {
        var transformador = CrearTransformador();
        var staging = new List<ProductoStaging>
        {
            new() { ProductoId = 1, NombreProducto = "Laptop", Precio = -1m }
        };

        var (productos, stats) = transformador.TransformarProductos(staging);

        Assert.Empty(productos);
        Assert.Equal(1, stats.RechazadosTotal);
    }

    [Fact]
    public void PrecioCero_EsAceptado()
    {
        var transformador = CrearTransformador();
        var staging = new List<ProductoStaging>
        {
            new() { ProductoId = 1, NombreProducto = "Muestra", Precio = 0m }
        };

        var (productos, stats) = transformador.TransformarProductos(staging);

        Assert.Single(productos);
        Assert.Equal(0m, productos[0].Precio);
    }

    [Fact]
    public void CategoriaVacia_AsignaCategoriaPorDefecto()
    {
        var transformador = CrearTransformador();
        var staging = new List<ProductoStaging>
        {
            new() { ProductoId = 1, NombreProducto = "Laptop", Categoria = "   ", Precio = 100m }
        };

        var (productos, _) = transformador.TransformarProductos(staging);

        Assert.Equal("Sin categoría", productos[0].Categoria);
    }

    [Fact]
    public void ExistenciasNegativas_SeConviertenACero()
    {
        var transformador = CrearTransformador();
        var staging = new List<ProductoStaging>
        {
            new() { ProductoId = 1, NombreProducto = "Laptop", Precio = 100m, Existencias = -3 }
        };

        var (productos, _) = transformador.TransformarProductos(staging);

        Assert.Equal(0, productos[0].Existencias);
    }

    [Fact]
    public void IdDuplicado_EsRechazadoComoDuplicado()
    {
        var transformador = CrearTransformador();
        var staging = new List<ProductoStaging>
        {
            new() { ProductoId = 1, NombreProducto = "Laptop A", Precio = 100m },
            new() { ProductoId = 1, NombreProducto = "Laptop B", Precio = 200m },
        };

        var (productos, stats) = transformador.TransformarProductos(staging);

        Assert.Single(productos);
        Assert.Equal(1, stats.Duplicados);
        Assert.Equal("Laptop A", productos[0].NombreProducto);
    }
}
