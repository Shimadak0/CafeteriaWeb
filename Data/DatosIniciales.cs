using CafeteriaWeb.Models;
using CafeteriaWeb.Services;
using Microsoft.EntityFrameworkCore;

namespace CafeteriaWeb.Data;

/// <summary>
/// Aplica las migraciones al arrancar. En desarrollo también carga productos,
/// usuarios de prueba y pedidos de ejemplo para que el reporte de ventas tenga datos.
/// </summary>
public static class DatosIniciales
{
    public const string ContrasenaDemo = "Cafe#2026";

    public static async Task InicializarAsync(IServiceProvider servicios, bool cargarDatosDePrueba)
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

            // Tablas de auditoría y de reportes automáticos (RNF de seguridad y de mantenibilidad).
            // Se crean con SQL para no depender de una nueva migración; "IF NOT EXISTS" las deja intactas si ya existen.
            await db.Database.ExecuteSqlRawAsync("""
                CREATE TABLE IF NOT EXISTS "Bitacora" (
                    "Id" bigserial PRIMARY KEY,
                    "Fecha" timestamptz NOT NULL DEFAULT now(),
                    "Tipo" varchar(40) NOT NULL,
                    "UsuarioId" integer NULL,
                    "NumeroControl" varchar(20) NULL,
                    "Detalle" varchar(500) NULL,
                    "Ip" varchar(64) NULL);
                CREATE INDEX IF NOT EXISTS "IX_Bitacora_Fecha" ON "Bitacora" ("Fecha");
                CREATE INDEX IF NOT EXISTS "IX_Bitacora_Tipo_Fecha" ON "Bitacora" ("Tipo", "Fecha");
                CREATE TABLE IF NOT EXISTS "ReportesGenerados" (
                    "Id" serial PRIMARY KEY,
                    "Periodo" varchar(10) NOT NULL,
                    "Desde" date NOT NULL,
                    "Hasta" date NOT NULL,
                    "GeneradoEn" timestamptz NOT NULL DEFAULT now(),
                    "Pdf" bytea NOT NULL,
                    UNIQUE ("Periodo", "Desde"));
                """);
        }

        if (!cargarDatosDePrueba) return;

        await using (var db = await fabrica.CreateDbContextAsync())
        {
            if (!await db.Productos.IgnoreQueryFilters().AnyAsync())
            {
                db.Productos.AddRange(
                    new Producto { Nombre = "Chilaquiles verdes", Descripcion = "Con pollo, crema y queso", Categoria = CategoriaProducto.Desayunos, Precio = 55, CantidadDisponible = 40 },
                    new Producto { Nombre = "Molletes", Descripcion = "Frijol, queso y pico de gallo", Categoria = CategoriaProducto.Desayunos, Precio = 40, CantidadDisponible = 30 },
                    new Producto { Nombre = "Enchiladas", Descripcion = "Tres piezas con arroz", Categoria = CategoriaProducto.Comidas, Precio = 60, CantidadDisponible = 0 },
                    new Producto { Nombre = "Torta de milanesa", Descripcion = "Con aguacate y frijoles", Categoria = CategoriaProducto.Comidas, Precio = 50, CantidadDisponible = 25 },
                    new Producto { Nombre = "Café americano", Descripcion = "Vaso de 12 oz", Categoria = CategoriaProducto.Bebidas, Precio = 20, CantidadDisponible = 80, RequierePreparacion = false },
                    new Producto { Nombre = "Agua de horchata", Descripcion = "Vaso de 1 L", Categoria = CategoriaProducto.Bebidas, Precio = 18, CantidadDisponible = 50, RequierePreparacion = false },
                    new Producto { Nombre = "Papas preparadas", Descripcion = "Con limón y salsa", Categoria = CategoriaProducto.Snacks, Precio = 25, CantidadDisponible = 40, RequierePreparacion = false },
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
            if (!await db.Usuarios.AnyAsync(u => u.NumeroControl == "ADMIN01"))
                await usuarios.CrearAsync(new Usuario { NumeroControl = "ADMIN01", Nombre = "Administrador del sistema", Rol = RolUsuario.AdministradorSistema }, ContrasenaDemo);
        }

        await using (var db = await fabrica.CreateDbContextAsync())
        {
            if (!await db.Pedidos.AnyAsync())
                await CrearPedidosDeEjemploAsync(db);
        }
    }

    /// <summary>Pedidos entregados de los últimos 7 días (datos ficticios para probar el reporte).</summary>
    private static async Task CrearPedidosDeEjemploAsync(CafeteriaDbContext db)
    {
        var alumno = await db.Usuarios.FirstOrDefaultAsync(u => u.Rol == RolUsuario.Alumno);
        var productos = await db.Productos.Where(p => p.CantidadDisponible > 0).ToListAsync();
        if (alumno is null || productos.Count == 0) return;

        var aleatorio = new Random(2026); // semilla fija: siempre los mismos datos
        var hoy = ZonaHoraria.Hoy();
        var pedidos = new List<Pedido>();

        for (var d = 7; d >= 1; d--)
        {
            var dia = hoy.AddDays(-d);
            var cantidadPedidos = aleatorio.Next(4, 9);
            for (var i = 0; i < cantidadPedidos; i++)
            {
                var hora = ZonaHoraria.InicioDelDiaUtc(dia).AddHours(aleatorio.Next(8, 15)).AddMinutes(aleatorio.Next(0, 60));
                var pedido = new Pedido
                {
                    UsuarioId = alumno.Id,
                    Folio = "TMP-" + Guid.NewGuid().ToString("N"),
                    Estado = EstadoPedido.Entregado,
                    CreadoEn = hora,
                    EntregadoEn = hora.AddMinutes(15)
                };
                foreach (var producto in productos.OrderBy(_ => aleatorio.Next()).Take(aleatorio.Next(1, 4)))
                {
                    pedido.Detalles.Add(new DetallePedido
                    {
                        ProductoId = producto.Id,
                        NombreProducto = producto.Nombre,
                        PrecioUnitario = producto.Precio,
                        Cantidad = aleatorio.Next(1, 3)
                    });
                    if (producto.RequierePreparacion) pedido.RequiereCocina = true;
                }
                pedido.Total = pedido.Detalles.Sum(x => x.PrecioUnitario * x.Cantidad);
                pedidos.Add(pedido);
            }
        }

        db.Pedidos.AddRange(pedidos);
        await db.SaveChangesAsync();
        foreach (var pedido in pedidos) pedido.Folio = $"CAF-{pedido.Id:D4}";
        await db.SaveChangesAsync();
    }
}
