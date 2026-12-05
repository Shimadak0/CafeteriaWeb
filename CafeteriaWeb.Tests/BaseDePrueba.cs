using System.Security.Claims;
using CafeteriaWeb.Data;
using CafeteriaWeb.Models;
using CafeteriaWeb.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace CafeteriaWeb.Tests;

/// <summary>
/// Base de datos real (SQLite en memoria) con todos los servicios del sistema conectados,
/// para las pruebas de integración. Cada prueba recibe una base nueva y vacía.
/// </summary>
public sealed class BaseDePrueba : IDisposable
{
    private readonly SqliteConnection conexion;

    public IDbContextFactory<CafeteriaDbContext> Fabrica { get; }
    public EventosPedidos Eventos { get; } = new();
    public UsuarioService Usuarios { get; }
    public SesionService Sesion { get; }
    public BitacoraService Bitacora { get; }
    public PedidoService Pedidos { get; }
    public ProductoService Productos { get; }
    public ReporteService Reportes { get; }
    public NotificacionService Notificaciones { get; }

    public const string Contrasena = "Cafe#2026";

    static BaseDePrueba()
    {
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
    }

    public BaseDePrueba()
    {
        conexion = new SqliteConnection("DataSource=:memory:");
        conexion.Open();
        var opciones = new DbContextOptionsBuilder<CafeteriaDbContext>().UseSqlite(conexion).Options;
        Fabrica = new FabricaPrueba(opciones);

        using (var db = Fabrica.CreateDbContext())
        {
            db.Database.EnsureCreated();
            db.Database.ExecuteSqlRaw("""
                CREATE TABLE "Bitacora" (
                    "Id" INTEGER PRIMARY KEY AUTOINCREMENT,
                    "Fecha" TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                    "Tipo" TEXT NOT NULL,
                    "UsuarioId" INTEGER NULL,
                    "NumeroControl" TEXT NULL,
                    "Detalle" TEXT NULL,
                    "Ip" TEXT NULL);
                """);
        }

        Usuarios = new UsuarioService(Fabrica);
        Sesion = new SesionService(Usuarios);
        Bitacora = new BitacoraService(Fabrica, NullLogger<BitacoraService>.Instance);
        Pedidos = new PedidoService(Fabrica, Eventos, Bitacora, Sesion, NullLogger<PedidoService>.Instance);
        Productos = new ProductoService(Fabrica, Bitacora, Sesion);
        Reportes = new ReporteService(Fabrica);
        Notificaciones = new NotificacionService(Fabrica);
    }

    public Task<Usuario> CrearAlumnoAsync(string numero = "24120001") =>
        Usuarios.CrearAsync(new Usuario { NumeroControl = numero, Nombre = "Alumno Prueba", Rol = RolUsuario.Alumno }, Contrasena);

    public Task<Usuario> CrearPersonalAsync(string numero = "CAF001") =>
        Usuarios.CrearAsync(new Usuario { NumeroControl = numero, Nombre = "Personal Prueba", Rol = RolUsuario.PersonalCafeteria }, Contrasena);

    public Task<Producto> CrearProductoAsync(string nombre, decimal precio, int cantidad, bool cocina = true) =>
        Productos.CrearAsync(new Producto
        {
            Nombre = nombre,
            Precio = precio,
            CantidadDisponible = cantidad,
            Categoria = CategoriaProducto.Comidas,
            RequierePreparacion = cocina
        });

    /// <summary>Simula que ese usuario abrió sesión en este circuito.</summary>
    public Task IniciarSesionAsync(Usuario usuario)
    {
        Sesion.Limpiar();
        var identidad = new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, usuario.Id.ToString()) }, "Prueba");
        return Sesion.CargarAsync(new ClaimsPrincipal(identidad));
    }

    public async Task<int> ExistenciasAsync(int productoId)
    {
        await using var db = await Fabrica.CreateDbContextAsync();
        return await db.Productos.IgnoreQueryFilters().Where(p => p.Id == productoId).Select(p => p.CantidadDisponible).SingleAsync();
    }

    public void Dispose() => conexion.Dispose();

    private sealed class FabricaPrueba(DbContextOptions<CafeteriaDbContext> opciones) : IDbContextFactory<CafeteriaDbContext>
    {
        public CafeteriaDbContext CreateDbContext() => new(opciones);
    }
}
