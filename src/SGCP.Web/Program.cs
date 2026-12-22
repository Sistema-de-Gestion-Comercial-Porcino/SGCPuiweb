using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;
using SGCP.Web.Models;
using SGCP.Web.Services;
var builder = WebApplication.CreateBuilder(args);
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true).AddEnvironmentVariables();
// 30-11-2026 · Para publicar la web detrás de un proxy inverso (la versión en línea).
// Sin esto la web ve cada pedido como http: UseHttpsRedirection lo redirige en bucle y la
// cookie de sesión (Secure en producción) no se emite. Solo se confía en redes privadas,
// que es donde vive el proxy; una cabecera X-Forwarded-For que llega de afuera se ignora.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownProxies.Clear();
    o.KnownIPNetworks.Clear();
    o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("10.0.0.0/8"));
    o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("172.16.0.0/12"));
    o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("192.168.0.0/16"));
});
// 30-11-2026 · No anunciar el servidor web en cada respuesta (cabecera Server).
builder.WebHost.ConfigureKestrel(o => o.AddServerHeader = false);
// 30-11-2026 · Fuera de desarrollo, las llaves que cifran la cookie de sesión y los tokens
// antifalsificación se guardan en disco (un volumen). Si quedaran en memoria, cada reinicio
// del contenedor cerraría todas las sesiones y haría fallar el formulario que se estaba llenando.
if (!builder.Environment.IsDevelopment())
    builder.Services.AddDataProtection()
        .PersistKeysToFileSystem(new DirectoryInfo(CarpetaLlaves(builder.Configuration["ProteccionDatos:Carpeta"], builder.Environment.ContentRootPath)))
        .SetApplicationName("SGCP.Web");
builder.Services.AddHttpContextAccessor();
builder.Services.AddMemoryCache();
builder.Services.Configure<SGCP.Web.Models.NegocioOpciones>(builder.Configuration.GetSection("Negocio"));
builder.Services.AddScoped<TiendaServicio>();
builder.Services.AddScoped<PlantillasMensajes>();
builder.Services.AddControllersWithViews(o => { o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true; o.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()); o.Filters.Add<FiltroApi>(); o.ModelBinderProviders.Insert(0, new ProveedorEnlaceDecimalInvariante()); SGCP.Web.Models.MensajesValidacion.Configurar(o); });
// 30-11-2026 · Todas las llamadas a la API llevan la IP del visitante (ver ReenvioIpVisitante).
builder.Services.AddTransient<ReenvioIpVisitante>();
builder.Services.ConfigureHttpClientDefaults(c => c.AddHttpMessageHandler<ReenvioIpVisitante>());
void Configurar(HttpClient http) { http.BaseAddress = new Uri(builder.Configuration["Api:UrlBase"] ?? "http://localhost:5081/api/v1/"); http.Timeout = TimeSpan.FromSeconds(20); }
builder.Services.AddHttpClient<ClienteApiBase>(Configurar);
builder.Services.AddHttpClient<AutenticacionApi>(Configurar);
builder.Services.AddHttpClient<UsuariosApi>(Configurar);
builder.Services.AddHttpClient<ClientesApi>(Configurar);
builder.Services.AddHttpClient<CatalogoApi>(Configurar);
builder.Services.AddHttpClient<PreciosApi>(Configurar);
builder.Services.AddHttpClient<CotizacionesApi>(Configurar);
builder.Services.AddHttpClient<PedidosApi>(Configurar);
builder.Services.AddHttpClient<ProduccionApi>(Configurar);
builder.Services.AddHttpClient<SanidadApi>(Configurar);
builder.Services.AddHttpClient<InventarioApi>(Configurar);
builder.Services.AddHttpClient<FrioApi>(Configurar);
builder.Services.AddHttpClient<CobranzaApi>(Configurar);
builder.Services.AddHttpClient<RepartoApi>(Configurar);
builder.Services.AddHttpClient<ReportesApi>(Configurar);
builder.Services.AddHttpClient<CamarasApi>(Configurar);
// 05-12-2026 · Sesion:SoloHttps (ver PoliticaSesion). Sin la llave, igual que antes.
var soloHttps = PoliticaSesion.SoloHttps(builder.Environment.IsDevelopment(), builder.Configuration["Sesion:SoloHttps"]);
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(o => { o.LoginPath = "/Cuenta/IniciarSesion"; o.AccessDeniedPath = "/Cuenta/SinPermiso"; o.ExpireTimeSpan = TimeSpan.FromHours(8); o.SlidingExpiration = false; o.Cookie.Name = "SGCP.Sesion"; o.Cookie.HttpOnly = true; o.Cookie.SameSite = SameSiteMode.Lax; o.Cookie.SecurePolicy = soloHttps ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest; });
builder.Services.AddAuthorization(o =>
{
    foreach (var permiso in new[] { "usuarios.consultar",
        "usuarios.administrar", "auditoria.consultar",
        "clientes.consultar",
        "clientes.administrar",
        "catalogo.consultar",
        "catalogo.administrar",
        "costos.consultar",
        "costos.administrar",
        "cotizaciones.consultar",
        "cotizaciones.solicitar",
        "cotizaciones.administrar",
        "cotizaciones.responder",
        "pedidos.consultar",
        "pedidos.administrar",
        "operacion.consultar",
        "precios.consultar",
        "produccion.consultar",
        "produccion.administrar",
        "inventario.consultar",
        "inventario.administrar",
        "frio.administrar",
        "cargos.administrar",
        "saldos.consultar",
        "pagos.administrar",
        "entregas.administrar",
        "entregas.revisar",
        "entregas.atender",
        "entregas.repartir",
        "reportes.consultar",
        "fiscal.administrar",
        "registros.eliminar" })
        o.AddPolicy(permiso, p => p.RequireAuthenticatedUser().RequireClaim("permiso",
        permiso));
    // Nota de venta, recibo y estado de cuenta: saldos.consultar, o el COMPRADOR (la API limita a su cliente).
    o.AddPolicy("documentos.comerciales", p => p.RequireAuthenticatedUser().RequireAssertion(c =>
        c.User.HasClaim("permiso", "saldos.consultar") || c.User.IsInRole("COMPRADOR")));
});
builder.Services.Configure<RequestLocalizationOptions>(o => { var boliviano = new[] { new CultureInfo("es-BO") }; o.DefaultRequestCulture = new Microsoft.AspNetCore.Localization.RequestCulture(boliviano[0]); o.SupportedCultures = boliviano; o.SupportedUICultures = boliviano; o.RequestCultureProviders.Clear(); });
var app = builder.Build();
// 30-11-2026 · Primero de todo: HTTPS, cookies y registros ya ven el esquema y la IP reales.
app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment()) app.UseExceptionHandler("/Cuenta/Error");
// Recorrido web 15 dic: un NotFound() o BadRequest() sin cuerpo dejaba una hoja en blanco; ahora muestra la página con el diseño.
app.UseStatusCodePagesWithReExecute("/Cuenta/Codigo/{0}");
if (soloHttps) { app.UseHsts(); app.UseHttpsRedirection(); }
app.Use(async (c, next) => { c.Response.Headers["X-Content-Type-Options"] = "nosniff"; c.Response.Headers["X-Frame-Options"] = "DENY"; c.Response.Headers["Referrer-Policy"] = "same-origin"; await next(); });
app.UseRequestLocalization();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllerRoute("default", "{controller=Inicio}/{action=Index}/{id?}");
app.Run();
// 22-12-2026 · Dónde se guardan las llaves de las cookies de sesión. Si se configuró ProteccionDatos:Carpeta, esa (y si no se
// puede escribir, falla al arrancar, como debe). Sin configurar, /datos/llaves, el volumen de Docker; fuera de Docker esa
// carpeta no existe y la web daba error 500 al primer formulario, así que se usa «llaves» junto a la aplicación.
static string CarpetaLlaves(string? configurada, string raiz)
{
    if (!string.IsNullOrWhiteSpace(configurada))
        return configurada;
    const string docker = "/datos/llaves";
    try
    {
        Directory.CreateDirectory(docker);
        var prueba = Path.Combine(docker, ".escritura-" + Guid.NewGuid().ToString("N"));
        File.WriteAllText(prueba, "");
        File.Delete(prueba);
        return docker;
    }
    catch (Exception e) when (e is UnauthorizedAccessException or IOException)
    {
        return Path.Combine(raiz, "llaves");
    }
}

public partial class Program { }
