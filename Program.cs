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
    .AddInteractiveServerComponents();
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
        opciones.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        opciones.LoginPath = "/login";
        opciones.LogoutPath = "/cuenta/salir";
        opciones.AccessDeniedPath = "/login";
        opciones.ExpireTimeSpan = TimeSpan.FromMinutes(20);
        opciones.SlidingExpiration = true;
    });
builder.Services.AddAuthorization();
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

app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseAntiforgery();

// Canjea el token de un solo uso creado por /login o /registro y escribe la cookie de sesión.
app.MapGet("/cuenta/entrar", async (string? token, TokensInicioSesion tokens, UsuarioService usuarios,
    HttpContext http, ILogger<Program> log) =>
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
    log.LogInformation("Inicio de sesión: {NumeroControl} ({Rol})", usuario.NumeroControl, usuario.Rol);

    return Results.LocalRedirect(usuario.EsPersonal ? "/admin/pedidos" : "/menu");
});

app.MapGet("/cuenta/salir", async (HttpContext http, ILogger<Program> log) =>
{
    var numero = http.User.FindFirst("numero_control")?.Value;
    await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    if (numero is not null) log.LogInformation("Cierre de sesión: {NumeroControl}", numero);
    return Results.LocalRedirect("/login");
});

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
