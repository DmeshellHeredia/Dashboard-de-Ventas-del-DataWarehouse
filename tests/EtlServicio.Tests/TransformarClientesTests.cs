using EtlServicio.Modelos.Staging;
using EtlServicio.Servicios;
using Microsoft.Extensions.Logging.Abstractions;

namespace EtlServicio.Tests;

public class TransformarClientesTests
{
    private static TransformadorDatos CrearTransformador() =>
        new(NullLogger<TransformadorDatos>.Instance);

    [Fact]
    public void ClienteValido_EsAceptado()
    {
        var transformador = CrearTransformador();
        var staging = new List<ClienteStaging>
        {
            new() { ClienteId = 1, Nombre = "Ana", Apellido = "López", Correo = "ana@mail.com" }
        };

        var (clientes, stats) = transformador.TransformarClientes(staging);

        Assert.Single(clientes);
        Assert.Equal(1, stats.Validos);
        Assert.Equal(0, stats.RechazadosTotal);
    }

    [Fact]
    public void IdNegativo_EsRechazado()
    {
        var transformador = CrearTransformador();
        var staging = new List<ClienteStaging>
        {
            new() { ClienteId = -1, Nombre = "Ana", Apellido = "López" }
        };

        var (clientes, stats) = transformador.TransformarClientes(staging);

        Assert.Empty(clientes);
        Assert.Equal(1, stats.RechazadosTotal);
    }

    [Fact]
    public void IdCero_EsRechazado()
    {
        var transformador = CrearTransformador();
        var staging = new List<ClienteStaging>
        {
            new() { ClienteId = 0, Nombre = "Ana", Apellido = "López" }
        };

        var (clientes, stats) = transformador.TransformarClientes(staging);

        Assert.Empty(clientes);
        Assert.Equal(1, stats.RechazadosTotal);
    }

    [Fact]
    public void NombreVacio_EsRechazado()
    {
        var transformador = CrearTransformador();
        var staging = new List<ClienteStaging>
        {
            new() { ClienteId = 1, Nombre = "   ", Apellido = "López" }
        };

        var (clientes, stats) = transformador.TransformarClientes(staging);

        Assert.Empty(clientes);
        Assert.Equal(1, stats.RechazadosTotal);
    }

    [Fact]
    public void ApellidoVacio_EsRechazado()
    {
        var transformador = CrearTransformador();
        var staging = new List<ClienteStaging>
        {
            new() { ClienteId = 1, Nombre = "Ana", Apellido = "" }
        };

        var (clientes, stats) = transformador.TransformarClientes(staging);

        Assert.Empty(clientes);
        Assert.Equal(1, stats.RechazadosTotal);
    }

    [Fact]
    public void IdDuplicado_EsRechazadoComoDuplicado()
    {
        var transformador = CrearTransformador();
        var staging = new List<ClienteStaging>
        {
            new() { ClienteId = 1, Nombre = "Ana",  Apellido = "López" },
            new() { ClienteId = 1, Nombre = "Ana2", Apellido = "García" },
        };

        var (clientes, stats) = transformador.TransformarClientes(staging);

        Assert.Single(clientes);
        Assert.Equal(1, stats.Duplicados);
        Assert.Equal(1, stats.RechazadosTotal);
    }

    [Fact]
    public void Correo_SeConvierteAMinusculas_YSeEliminanEspacios()
    {
        var transformador = CrearTransformador();
        var staging = new List<ClienteStaging>
        {
            new() { ClienteId = 1, Nombre = "Ana", Apellido = "López", Correo = "  ANA@MAIL.COM  " }
        };

        var (clientes, _) = transformador.TransformarClientes(staging);

        Assert.Equal("ana@mail.com", clientes[0].Correo);
    }

    [Fact]
    public void ListaVacia_RetornaListaVaciaSinErrores()
    {
        var transformador = CrearTransformador();

        var (clientes, stats) = transformador.TransformarClientes(new List<ClienteStaging>());

        Assert.Empty(clientes);
        Assert.Equal(0, stats.TotalRecibidos);
        Assert.Equal(0, stats.RechazadosTotal);
    }

    [Fact]
    public void NombreYApellido_SeEliminanEspaciosAlrededor()
    {
        var transformador = CrearTransformador();
        var staging = new List<ClienteStaging>
        {
            new() { ClienteId = 1, Nombre = "  Juan ", Apellido = "  Pérez  " }
        };

        var (clientes, _) = transformador.TransformarClientes(staging);

        Assert.Equal("Juan",  clientes[0].Nombre);
        Assert.Equal("Pérez", clientes[0].Apellido);
    }
}
