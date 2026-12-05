using System.Security.Claims;
using CafeteriaWeb.Components;
using CafeteriaWeb.Data;
using CafeteriaWeb.Models;
using CafeteriaWeb.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// En Railway (u otro hosting con contenedores) el puerto llega en la variable PORT.
var puerto = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrEmpty(puerto))
    builder.WebHost.UseUrls($"http://0.0.0.0:{puerto}");

// El hosting pone un proxy con HTTPS delante de la app; así la app sabe que la petición original era HTTPS.
builder.Services.Configure<ForwardedHeadersOptions>(opciones =>
{
    opciones.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    opciones.KnownNetworks.Clear();
    opciones.KnownProxies.Clear();
});

// QuestPDF (reporte de ventas en PDF): licencia gratuita para proyectos escolares y equipos pequeños.
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents(opciones =>
    {
        // RNF de fiabilidad: si la conexión se corta, el servidor guarda la sesión de Blazor
        // (incluido el carrito) al menos 3 minutos para que el usuario se reconecte sin perder nada.
        opciones.DisconnectedCircuitRetentionPeriod = TimeSpan.FromMinutes(3);
        opciones.DisconnectedCircuitMaxRetained = 200;
    });
builder.Services.AddBlazorBootstrap();

// Base de datos (PostgreSQL). En Blazor Server se usa una fábrica de DbContext
// para que cada operación tenga su propio contexto.
builder.Services.AddDbContextFactory<CafeteriaDbContext>(opciones =>
    opciones.UseNpgsql(builder.Configuration.GetConnectionString("Cafeteria")));

// Autenticación con cookie: la sesión expira tras 20 minutos de inactividad (RNF de seguridad).
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(opciones =>
    {
        opciones.Cookie.Name = "CafeITM.Sesion";
        opciones.Cookie.HttpOnly = true;
        opciones.Cookie.SameSite = SameSiteMode.Lax;
        // En producción la cookie solo viaja por HTTPS (hallazgo de Mozilla Observatory).
        opciones.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        opciones.LoginPath = "/login";
        opciones.LogoutPath = "/cuenta/salir";
        opciones.AccessDeniedPath = "/login";
        opciones.ExpireTimeSpan = TimeSpan.FromMinutes(20);
        opciones.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();

// La cookie antifalsificación de los formularios también exige HTTPS en producción.
builder.Services.AddAntiforgery(opciones =>
{
    if (!builder.Environment.IsDevelopment())
        opciones.Cookie.SecurePolicy = CookieSecurePolicy.Always;
});

// HSTS de un año: el navegador recuerda que este sitio solo se abre con HTTPS.
builder.Services.AddHsts(opciones => opciones.MaxAge = TimeSpan.FromDays(365));
builder.Services.AddCascadingAuthenticationState();

builder.Services.AddSingleton<TokensInicioSesion>();
builder.Services.AddSingleton<EventosPedidos>();
builder.Services.AddSingleton<AlmacenImagenes>();
builder.Services.AddScoped<SesionService>();
builder.Services.AddScoped<CarritoService>();
builder.Services.AddScoped<ProductoService>();
builder.Services.AddScoped<UsuarioService>();
builder.Services.AddScoped<PedidoService>();
builder.Services.AddScoped<NotificacionService>();
builder.Services.AddScoped<ReporteService>();
builder.Services.AddSingleton<ProteccionAcceso>();
builder.Services.AddSingleton<BitacoraService>();
builder.Services.AddSingleton<ReportesGuardadosService>();
builder.Services.AddHostedService<GeneradorReportesAutomaticos>();

var app = builder.Build();

app.UseForwardedHeaders();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

// Aplica las migraciones pendientes; en desarrollo también carga datos de prueba.
await DatosIniciales.InicializarAsync(app.Services, cargarDatosDePrueba: app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Cafeteria:DatosDePrueba"));

app.UseHttpsRedirection();

// RNF de seguridad: cabeceras que evitan que la página se incruste en otros sitios
// y que el navegador adivine tipos de archivo.
app.Use(async (contexto, siguiente) =>
{
    var cabeceras = contexto.Response.Headers;
    cabeceras["X-Content-Type-Options"] = "nosniff";
    cabeceras["X-Frame-Options"] = "DENY";
    cabeceras["Referrer-Policy"] = "strict-origin-when-cross-origin";
    cabeceras["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    // Política de seguridad de contenido (CSP): solo se ejecutan scripts propios y de cdn.jsdelivr.net
    // (Bootstrap), lo que bloquea scripts inyectados (XSS). Blazor Server usa WebSocket al mismo sitio.
    cabeceras["Content-Security-Policy"] =
        "default-src 'self'; " +
        "script-src 'self' https://cdn.jsdelivr.net; " +
        "style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net; " +
        "font-src 'self' https://cdn.jsdelivr.net; " +
        "img-src 'self' data: blob: https:; " +
        "connect-src 'self' wss: ws:; " +
        "object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";
    cabeceras["Cross-Origin-Opener-Policy"] = "same-origin";
    await siguiente();
});

app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

// Canjea el token de un solo uso creado por /login o /registro y escribe la cookie de sesión.
app.MapGet("/cuenta/entrar", async (string? token, TokensInicioSesion tokens, UsuarioService usuarios,
    HttpContext http, BitacoraService bitacora) =>
{
    var usuarioId = tokens.Consumir(token);
    if (usuarioId is null) return Results.LocalRedirect("/login?expirado=1");

    var usuario = await usuarios.ObtenerPorIdAsync(usuarioId.Value);
    if (usuario is null) return Results.LocalRedirect("/login");

    var identidad = new ClaimsIdentity(new[]
    {
        new Claim(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
        new Claim(ClaimTypes.Name, usuario.Nombre),
        new Claim(ClaimTypes.Role, usuario.Rol.ToString()),
        new Claim("numero_control", usuario.NumeroControl)
    }, CookieAuthenticationDefaults.AuthenticationScheme);

    await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identidad));
    await bitacora.RegistrarAsync(TipoEvento.InicioSesion, usuario.Id, usuario.NumeroControl,
        $"Rol: {usuario.Rol}", http.Connection.RemoteIpAddress?.ToString());

    return Results.LocalRedirect(usuario.EsPersonal ? "/admin/pedidos" : "/menu");
});

app.MapGet("/cuenta/salir", async (string? motivo, HttpContext http, BitacoraService bitacora) =>
{
    var numero = http.User.FindFirst("numero_control")?.Value;
    int.TryParse(http.User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var usuarioId);
    await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

    var porInactividad = motivo == "inactividad";
    if (numero is not null)
        await bitacora.RegistrarAsync(porInactividad ? TipoEvento.CierrePorInactividad : TipoEvento.CierreSesion,
            usuarioId, numero, ip: http.Connection.RemoteIpAddress?.ToString());
    return Results.LocalRedirect(porInactividad ? "/login?inactividad=1" : "/login");
});

// Mientras el usuario está activo en la página, el navegador llama aquí cada pocos minutos para
// renovar la cookie (expiración deslizante de 20 min). Si deja de haber actividad, la sesión vence.
app.MapGet("/cuenta/renovar", () => Results.NoContent()).RequireAuthorization();

// RNF de disponibilidad: el hosting consulta esta ruta para saber si la app y la base de datos responden.
app.MapGet("/salud", async (IDbContextFactory<CafeteriaDbContext> fabrica, CancellationToken ct) =>
{
    await using var db = await fabrica.CreateDbContextAsync(ct);
    return await db.Database.CanConnectAsync(ct)
        ? Results.Ok(new { estado = "ok", hora = DateTime.UtcNow })
        : Results.Problem("Sin conexión con la base de datos", statusCode: 503);
});

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
