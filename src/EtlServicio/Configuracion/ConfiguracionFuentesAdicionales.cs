namespace EtlServicio.Configuracion;

public class ConfiguracionFuentesAdicionales
{
    //  Fuente 1: API REST de sucursal adicional (src/ApiVentas, puerto 5100) 
    public bool   EjecutarApi      { get; set; } = false;
    public string UrlClientesApi   { get; set; } = "http://localhost:5100/api/clientes";
    public string UrlProductosApi  { get; set; } = "http://localhost:5100/api/productos";

    //  Fuente 2: Base de datos externa (ventas_externa en MySQL local) 
    public bool   EjecutarBaseExterna          { get; set; } = false;
    public string CadenaConexionBaseExterna     { get; set; } = string.Empty;
}
