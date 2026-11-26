using CafeteriaWeb.Components;
using CafeteriaWeb.Data;
using CafeteriaWeb.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddBlazorBootstrap();

// Base de datos (SQL Server). En Blazor Server se usa una fábrica de DbContext
// para que cada operación tenga su propio contexto.
builder.Services.AddDbContextFactory<CafeteriaDbContext>(opciones =>
    opciones.UseSqlServer(builder.Configuration.GetConnectionString("Cafeteria")));

builder.Services.AddScoped<SesionService>();
builder.Services.AddScoped<ProductoService>();
builder.Services.AddScoped<UsuarioService>();
builder.Services.AddSingleton<AlmacenImagenes>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
else
{
    // Aplica las migraciones y carga productos y usuarios de prueba.
    await DatosIniciales.InicializarAsync(app.Services);
}

app.UseHttpsRedirection();

app.UseStaticFiles();
app.UseAntiforgery();

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
