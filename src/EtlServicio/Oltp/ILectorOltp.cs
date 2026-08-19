using EtlServicio.Modelos.Staging;

namespace EtlServicio.Oltp;

/// Extrae las entidades de la base TRANSACCIONAL (ventas_oltp) y las
/// devuelve con la misma forma "plana" que usa el staging, de modo que
/// el resto del pipeline (transformación y carga) no cambia.
///
/// Reconstruye los campos de texto (ciudad, país, categoría, estado) a
/// partir de las tablas normalizadas mediante JOIN, deshaciendo la
/// normalización solo para alimentar staging.
public interface ILectorOltp
{
    Task<List<ClienteStaging>>      LeerClientesAsync();
    Task<List<ProductoStaging>>     LeerProductosAsync();
    Task<List<OrdenStaging>>        LeerOrdenesAsync();
    Task<List<DetalleOrdenStaging>> LeerDetalleOrdenesAsync();
}
