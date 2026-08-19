using EtlServicio.Modelos.Staging;

namespace EtlServicio.Servicios;

/// Abstrae la lectura de una fuente de datos basada en archivos hacia los
/// modelos de staging. Permite cambiar el formato de origen (CSV, Excel, XML…)
/// sin modificar el orquestador ni el pipeline: basta con crear una nueva
/// implementación de esta interfaz y registrarla en el contenedor de DI.
public interface ILectorFuente
{
    List<ClienteStaging>      LeerClientes(string ruta);
    List<ProductoStaging>     LeerProductos(string ruta);
    List<OrdenStaging>        LeerOrdenes(string ruta);
    List<DetalleOrdenStaging> LeerDetalleOrdenes(string ruta);
}
