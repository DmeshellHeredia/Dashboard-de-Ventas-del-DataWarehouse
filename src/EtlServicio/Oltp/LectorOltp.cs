using EtlServicio.Configuracion;
using EtlServicio.Modelos.Staging;
using Microsoft.Extensions.Logging;
using MySql.Data.MySqlClient;

namespace EtlServicio.Oltp;

public class LectorOltp : ILectorOltp
{
    private readonly ILogger<LectorOltp> _logger;
    private readonly ConfiguracionEtl    _config;

    public LectorOltp(ILogger<LectorOltp> logger, ConfiguracionEtl config)
    {
        _logger = logger;
        _config = config;
    }

    public async Task<List<ClienteStaging>> LeerClientesAsync()
    {
        var clientes = new List<ClienteStaging>();

        // Deshace la normalización: ciudad y país vuelven a ser texto vía JOIN.
        const string sql = """
            SELECT c.cliente_id, c.nombre, c.apellido, c.correo, c.telefono,
                   COALESCE(ci.nombre, '') AS ciudad,
                   COALESCE(p.nombre,  '') AS pais
            FROM   clientes c
            LEFT JOIN ciudades ci ON c.ciudad_id = ci.ciudad_id
            LEFT JOIN paises   p  ON ci.pais_id  = p.pais_id
            ORDER BY c.cliente_id
            """;

        await EjecutarAsync("clientes", sql, lector =>
        {
            clientes.Add(new ClienteStaging
            {
                ClienteId = lector.GetInt32(lector.GetOrdinal("cliente_id")),
                Nombre    = lector.GetString(lector.GetOrdinal("nombre")),
                Apellido  = lector.GetString(lector.GetOrdinal("apellido")),
                Correo    = LeerTexto(lector, "correo"),
                Telefono  = LeerTexto(lector, "telefono"),
                Ciudad    = lector.GetString(lector.GetOrdinal("ciudad")),
                Pais      = lector.GetString(lector.GetOrdinal("pais")),
                EstadoCarga = "CARGADO",
            });
        });

        return clientes;
    }

    public async Task<List<ProductoStaging>> LeerProductosAsync()
    {
        var productos = new List<ProductoStaging>();

        const string sql = """
            SELECT pr.producto_id, pr.nombre_producto,
                   cat.nombre AS categoria,
                   pr.precio, pr.existencias
            FROM   productos  pr
            JOIN   categorias cat ON pr.categoria_id = cat.categoria_id
            ORDER BY pr.producto_id
            """;

        await EjecutarAsync("productos", sql, lector =>
        {
            productos.Add(new ProductoStaging
            {
                ProductoId     = lector.GetInt32(lector.GetOrdinal("producto_id")),
                NombreProducto = lector.GetString(lector.GetOrdinal("nombre_producto")),
                Categoria      = lector.GetString(lector.GetOrdinal("categoria")),
                Precio         = lector.GetDecimal(lector.GetOrdinal("precio")),
                Existencias    = lector.GetInt32(lector.GetOrdinal("existencias")),
                EstadoCarga    = "CARGADO",
            });
        });

        return productos;
    }

    public async Task<List<OrdenStaging>> LeerOrdenesAsync()
    {
        var ordenes = new List<OrdenStaging>();

        const string sql = """
            SELECT o.orden_id, o.cliente_id, o.fecha_orden,
                   e.nombre AS estado
            FROM   ordenes       o
            JOIN   estados_orden e ON o.estado_id = e.estado_id
            ORDER BY o.orden_id
            """;

        await EjecutarAsync("ordenes", sql, lector =>
        {
            ordenes.Add(new OrdenStaging
            {
                OrdenId    = lector.GetInt32(lector.GetOrdinal("orden_id")),
                ClienteId  = lector.GetInt32(lector.GetOrdinal("cliente_id")),
                // Staging guarda la fecha como texto crudo; se parsea en transformación.
                FechaOrden = lector.GetDateTime(lector.GetOrdinal("fecha_orden")).ToString("yyyy-MM-dd"),
                Estado     = lector.GetString(lector.GetOrdinal("estado")),
                EstadoCarga = "CARGADO",
            });
        });

        return ordenes;
    }

    public async Task<List<DetalleOrdenStaging>> LeerDetalleOrdenesAsync()
    {
        var detalles = new List<DetalleOrdenStaging>();

        // total = cantidad * precio_unit en el OLTP; se mapea a PrecioTotalCsv,
        // que la transformación ignora y recalcula con el precio del catálogo.
        const string sql = """
            SELECT d.orden_id, d.producto_id, d.cantidad, d.total
            FROM   detalle_ordenes d
            ORDER BY d.orden_id, d.detalle_id
            """;

        await EjecutarAsync("detalle_ordenes", sql, lector =>
        {
            detalles.Add(new DetalleOrdenStaging
            {
                OrdenId        = lector.GetInt32(lector.GetOrdinal("orden_id")),
                ProductoId     = lector.GetInt32(lector.GetOrdinal("producto_id")),
                Cantidad       = lector.GetInt32(lector.GetOrdinal("cantidad")),
                PrecioTotalCsv = lector.GetDecimal(lector.GetOrdinal("total")),
                EstadoCarga    = "CARGADO",
            });
        });

        return detalles;
    }

    /// Abre la conexión, ejecuta la consulta y aplica <paramref name="mapear"/>
    /// a cada fila. Centraliza el manejo de conexión y errores.
    private async Task EjecutarAsync(string entidad, string sql, Action<MySqlDataReader> mapear)
    {
        try
        {
            await using var conexion = new MySqlConnection(_config.CadenaConexionOltp);
            await conexion.OpenAsync();

            await using var cmd    = new MySqlCommand(sql, conexion);
            await using var lector = (MySqlDataReader)await cmd.ExecuteReaderAsync();

            int filas = 0;
            while (await lector.ReadAsync())
            {
                mapear(lector);
                filas++;
            }

            _logger.LogInformation("OLTP: {N} {Entidad} leídos desde ventas_oltp", filas, entidad);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "No se pudo leer '{Entidad}' desde la base transaccional ventas_oltp", entidad);
            throw;
        }
    }

    private static string LeerTexto(MySqlDataReader lector, string columna)
    {
        int i = lector.GetOrdinal(columna);
        return lector.IsDBNull(i) ? string.Empty : lector.GetString(i);
    }
}
