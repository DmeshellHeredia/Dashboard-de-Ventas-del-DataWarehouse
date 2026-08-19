using EtlServicio.Servicios;
using Microsoft.Extensions.Logging.Abstractions;

namespace EtlServicio.Tests.Integracion;

/// Tests de integración: LectorCsv + TransformadorDatos sin base de datos.
/// Se crean archivos CSV temporales en disco, se leen con LectorCsv y se
/// transforman con TransformadorDatos. La carpeta temporal se borra al final.
public class PipelineCsvTests : IDisposable
{
    private readonly string _directorioTemp;
    private readonly LectorCsv _lectorCsv;
    private readonly TransformadorDatos _transformador;

    public PipelineCsvTests()
    {
        _directorioTemp = Path.Combine(Path.GetTempPath(), "etl_tests_" + Path.GetRandomFileName());
        Directory.CreateDirectory(_directorioTemp);
        _lectorCsv    = new LectorCsv(NullLogger<LectorCsv>.Instance);
        _transformador = new TransformadorDatos(NullLogger<TransformadorDatos>.Instance);
    }

    public void Dispose() => Directory.Delete(_directorioTemp, recursive: true);

    private string CrearCsv(string nombre, string contenido)
    {
        var ruta = Path.Combine(_directorioTemp, nombre);
        File.WriteAllText(ruta, contenido, System.Text.Encoding.UTF8);
        return ruta;
    }

    // Lectura CSV

    [Fact]
    public void LeerClientes_DesdeArchivoCsv_MapeoDeColumnasEsCorrecto()
    {
        var ruta = CrearCsv("clientes.csv",
            "CustomerID,FirstName,LastName,Email,Phone,City,Country\n" +
            "1,Ana,López,ANA@MAIL.COM,555-1234,Madrid,España\n");

        var staging = _lectorCsv.LeerClientes(ruta);

        Assert.Single(staging);
        var c = staging[0];
        Assert.Equal(1,             c.ClienteId);
        Assert.Equal("Ana",         c.Nombre);
        Assert.Equal("López",       c.Apellido);
        Assert.Equal("ANA@MAIL.COM",c.Correo);   // normalización es responsabilidad del transformador
        Assert.Equal("Madrid",      c.Ciudad);
        Assert.Equal("España",      c.Pais);
    }

    [Fact]
    public void LeerProductos_DesdeArchivoCsv_PrecioYExistenciasMapeados()
    {
        var ruta = CrearCsv("productos.csv",
            "ProductID,ProductName,Category,Price,Stock\n" +
            "10,Laptop,Electrónica,999.99,5\n");

        var staging = _lectorCsv.LeerProductos(ruta);

        Assert.Single(staging);
        Assert.Equal(10,         staging[0].ProductoId);
        Assert.Equal("Laptop",   staging[0].NombreProducto);
        Assert.Equal(999.99m,    staging[0].Precio);
        Assert.Equal(5,          staging[0].Existencias);
    }

    [Fact]
    public void LeerClientes_FilaMalformada_NoInterrumpeElProcesoYContinua()
    {
        var ruta = CrearCsv("clientes_rotos.csv",
            "CustomerID,FirstName,LastName,Email,Phone,City,Country\n" +
            "no-es-numero,Roto,Apellido,x@x.com,,Ciudad,País\n" +
            "2,Maria,Soto,m@x.com,,Bogotá,Colombia\n");

        var staging = _lectorCsv.LeerClientes(ruta);

        // La fila malformada (ID no numérico) es omitida; la segunda fila válida sí se lee
        Assert.Single(staging);
        Assert.Equal(2, staging[0].ClienteId);
    }

    [Fact]
    public void LeerClientes_ColumnaAdicionalDesconocida_NoRompeLectura()
    {
        var ruta = CrearCsv("clientes_extra.csv",
            "CustomerID,FirstName,LastName,Email,Phone,City,Country,ColumnaExtra\n" +
            "1,Pedro,Ruiz,p@x.com,,Lima,Perú,valor_ignorado\n");

        var staging = _lectorCsv.LeerClientes(ruta);

        Assert.Single(staging);
        Assert.Equal(1, staging[0].ClienteId);
    }

    // Pipeline parcial: LectorCsv → TransformadorDatos

    [Fact]
    public void Pipeline_ClientesLeidos_YTransformados_ConteosConcuerdan()
    {
        var ruta = CrearCsv("clientes.csv",
            "CustomerID,FirstName,LastName,Email,Phone,City,Country\n" +
            "1,Ana,López,ana@mail.com,,Madrid,España\n" +
            "2,Luis,García,luis@mail.com,,Lima,Perú\n" +
            "0,Inválido,SinId,x@x.com,,,\n");           // ID=0 → rechazado

        var staging = _lectorCsv.LeerClientes(ruta);
        var (clientes, stats) = _transformador.TransformarClientes(staging);

        Assert.Equal(3, stats.TotalRecibidos);
        Assert.Equal(2, stats.Validos);
        Assert.Equal(1, stats.RechazadosTotal);
        Assert.Equal(2, clientes.Count);
    }

    [Fact]
    public void Pipeline_DuplicadosEnCSV_SeDetectanYEliminan()
    {
        var ruta = CrearCsv("clientes_dup.csv",
            "CustomerID,FirstName,LastName,Email,Phone,City,Country\n" +
            "5,Ana,López,ana@mail.com,,,\n" +
            "5,Ana,López,ana@mail.com,,,\n" +   // duplicado exacto
            "6,Luis,García,luis@mail.com,,,\n");

        var staging = _lectorCsv.LeerClientes(ruta);
        var (clientes, stats) = _transformador.TransformarClientes(staging);

        Assert.Equal(2, clientes.Count);
        Assert.Equal(1, stats.Duplicados);
    }

    [Fact]
    public void Pipeline_TotalCalculadoDesdeCatalogo_NoDesdeCSV()
    {
        // El CSV dice TotalPrice = 999 pero el catálogo tiene el producto a 50.
        // El transformador debe calcular 3 × 50 = 150, ignorar el 999.
        var rutaDetalle = CrearCsv("detalle.csv",
            "OrderID,ProductID,Quantity,TotalPrice\n" +
            "100,10,3,999\n");

        var staging = _lectorCsv.LeerDetalleOrdenes(rutaDetalle);
        var ordenesValidas    = new HashSet<int> { 100 };
        var preciosPorProducto = new Dictionary<int, decimal> { [10] = 50m };

        var (detalles, _) = _transformador.TransformarDetalleOrdenes(staging, ordenesValidas, preciosPorProducto);

        Assert.Single(detalles);
        Assert.Equal(150m, detalles[0].Total);
        Assert.Equal(50m,  detalles[0].PrecioUnit);
    }

    [Fact]
    public void Pipeline_DetalleConOrdenInexistente_EsRechazado()
    {
        var rutaDetalle = CrearCsv("detalle_huerfano.csv",
            "OrderID,ProductID,Quantity,TotalPrice\n" +
            "999,10,2,100\n");   // OrderID 999 no existe

        var staging = _lectorCsv.LeerDetalleOrdenes(rutaDetalle);
        var ordenesValidas    = new HashSet<int> { 1, 2, 3 };   // 999 no está
        var preciosPorProducto = new Dictionary<int, decimal> { [10] = 50m };

        var (detalles, stats) = _transformador.TransformarDetalleOrdenes(staging, ordenesValidas, preciosPorProducto);

        Assert.Empty(detalles);
        Assert.Equal(1, stats.RechazadosPorOrdenInexistente);
    }

    [Fact]
    public void Pipeline_ClientesSinNombre_RechazadosAlTransformar()
    {
        // LectorCsv lee la fila (es sintácticamente válida); TransformadorDatos la rechaza por nombre vacío
        var ruta = CrearCsv("clientes_sin_nombre.csv",
            "CustomerID,FirstName,LastName,Email,Phone,City,Country\n" +
            "1,,López,x@x.com,,,\n" +
            "2,María,Gómez,m@x.com,,,\n");

        var staging = _lectorCsv.LeerClientes(ruta);
        var (clientes, stats) = _transformador.TransformarClientes(staging);

        Assert.Single(clientes);
        Assert.Equal(1, stats.RechazadosTotal);
        Assert.Equal("María", clientes[0].Nombre);
    }
}
