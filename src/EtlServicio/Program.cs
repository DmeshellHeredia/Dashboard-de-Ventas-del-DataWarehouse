using EtlServicio;
using EtlServicio.Api;
using EtlServicio.BaseDatosExterna;
using EtlServicio.Configuracion;
using EtlServicio.Oltp;
using EtlServicio.Servicios;

var builder = Host.CreateApplicationBuilder(args);

var seccionEtl = builder.Configuration.GetSection("ConfiguracionEtl");
var config = seccionEtl.Get<ConfiguracionEtl>()
    ?? throw new InvalidOperationException("Falta la sección 'ConfiguracionEtl' en appsettings.json");

var configPrueba = builder.Configuration
    .GetSection("PruebasRendimiento")
    .Get<ConfiguracionPruebaRendimiento>()
    ?? new ConfiguracionPruebaRendimiento();

var configFuentes = builder.Configuration
    .GetSection("FuentesAdicionales")
    .Get<ConfiguracionFuentesAdicionales>()
    ?? new ConfiguracionFuentesAdicionales();

builder.Services.AddSingleton(config);
builder.Services.AddSingleton(configPrueba);
builder.Services.AddSingleton(configFuentes);
builder.Services.AddHttpClient<IServicioApiVentas, ServicioApiVentas>();
builder.Services.AddSingleton<IServicioBaseExterna, ServicioBaseExterna>();
builder.Services.AddSingleton<ILectorFuente, LectorCsv>();
builder.Services.AddSingleton<ILectorOltp, LectorOltp>();
builder.Services.AddSingleton<SembradorOltp>();
builder.Services.AddSingleton<CargadorStaging>();
builder.Services.AddSingleton<TransformadorDatos>();
builder.Services.AddSingleton<CargadorAnalitico>();
builder.Services.AddSingleton<PruebaRendimientoStaging>();
builder.Services.AddSingleton<PruebaRendimientoCompleta>();
builder.Services.AddSingleton<ServicioRegistroEtl>();
builder.Services.AddSingleton<ServicioReporteCalidadDatos>();
builder.Services.AddHostedService<TrabajadorEtl>();

var host = builder.Build();
await host.RunAsync();
