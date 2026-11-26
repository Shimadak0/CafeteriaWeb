using CafeteriaWeb.Models;
using CafeteriaWeb.Services;
using Microsoft.EntityFrameworkCore;

namespace CafeteriaWeb.Data;

/// <summary>
/// Datos de prueba para desarrollo: productos de ejemplo y dos usuarios demo.
/// Solo se ejecuta en el entorno Development.
/// </summary>
public static class DatosIniciales
{
    public const string ContrasenaDemo = "Cafe#2026";

    public static async Task InicializarAsync(IServiceProvider servicios)
    {
        using var alcance = servicios.CreateScope();
        var fabrica = alcance.ServiceProvider.GetRequiredService<IDbContextFactory<CafeteriaDbContext>>();
        var usuarios = alcance.ServiceProvider.GetRequiredService<UsuarioService>();

        await using (var db = await fabrica.CreateDbContextAsync())
        {
            if (!db.Database.GetMigrations().Any())
                throw new InvalidOperationException(
                    "No hay migraciones. En la terminal del proyecto ejecuta: dotnet ef migrations add Inicial " +
                    "(o en Visual Studio, Consola del Administrador de paquetes: Add-Migration Inicial).");

            await db.Database.MigrateAsync();

            if (!await db.Productos.IgnoreQueryFilters().AnyAsync())
            {
                db.Productos.AddRange(
                    new Producto { Nombre = "Chilaquiles verdes", Descripcion = "Con pollo, crema y queso", Categoria = CategoriaProducto.Desayunos, Precio = 55, CantidadDisponible = 12 },
                    new Producto { Nombre = "Molletes", Descripcion = "Frijol, queso y pico de gallo", Categoria = CategoriaProducto.Desayunos, Precio = 40, CantidadDisponible = 8 },
                    new Producto { Nombre = "Enchiladas", Descripcion = "Tres piezas con arroz", Categoria = CategoriaProducto.Comidas, Precio = 60, CantidadDisponible = 0 },
                    new Producto { Nombre = "Torta de milanesa", Descripcion = "Con aguacate y frijoles", Categoria = CategoriaProducto.Comidas, Precio = 50, CantidadDisponible = 6 },
                    new Producto { Nombre = "Café americano", Descripcion = "Vaso de 12 oz", Categoria = CategoriaProducto.Bebidas, Precio = 20, CantidadDisponible = 30, RequierePreparacion = false },
                    new Producto { Nombre = "Agua de horchata", Descripcion = "Vaso de 1 L", Categoria = CategoriaProducto.Bebidas, Precio = 18, CantidadDisponible = 15, RequierePreparacion = false },
                    new Producto { Nombre = "Papas preparadas", Descripcion = "Con limón y salsa", Categoria = CategoriaProducto.Snacks, Precio = 25, CantidadDisponible = 20, RequierePreparacion = false },
                    new Producto { Nombre = "Fruta picada", Descripcion = "Vaso con chile y limón", Categoria = CategoriaProducto.Snacks, Precio = 25, CantidadDisponible = 4, RequierePreparacion = false });
                await db.SaveChangesAsync();
            }
        }

        await using (var db = await fabrica.CreateDbContextAsync())
        {
            if (!await db.Usuarios.AnyAsync())
            {
                await usuarios.CrearAsync(new Usuario { NumeroControl = "24120001", Nombre = "Alumno Demo", Rol = RolUsuario.Alumno }, ContrasenaDemo);
                await usuarios.CrearAsync(new Usuario { NumeroControl = "CAF001", Nombre = "Personal Demo", Rol = RolUsuario.PersonalCafeteria }, ContrasenaDemo);
            }
        }
    }
}
