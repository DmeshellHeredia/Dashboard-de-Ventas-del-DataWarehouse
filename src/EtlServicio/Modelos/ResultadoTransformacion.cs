using EtlServicio.Modelos.Analitico;

namespace EtlServicio.Modelos;

public class ResultadoTransformacion
{
    public List<Cliente>      Clientes  { get; set; } = new();
    public List<Producto>     Productos { get; set; } = new();
    public List<Orden>        Ordenes   { get; set; } = new();
    public List<DetalleOrden> Detalles  { get; set; } = new();

    public EstadisticasTransformacion EstadisticasClientes  { get; set; } = new() { Entidad = "Clientes" };
    public EstadisticasTransformacion EstadisticasProductos { get; set; } = new() { Entidad = "Productos" };
    public EstadisticasTransformacion EstadisticasOrdenes   { get; set; } = new() { Entidad = "Órdenes" };
    public EstadisticasTransformacion EstadisticasDetalles  { get; set; } = new() { Entidad = "Detalles de Orden" };
}
