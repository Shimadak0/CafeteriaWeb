using CafeteriaWeb.Data;
using CafeteriaWeb.Models;
using Microsoft.EntityFrameworkCore;

namespace CafeteriaWeb.Services;

/// <summary>
/// Gestión del menú por parte del personal de la cafetería:
/// RF-12 Crear menú, RF-13 Modificar menú, RF-14 Eliminar producto.
/// </summary>
public class ProductoService(IDbContextFactory<CafeteriaDbContext> fabrica, BitacoraService bitacora, SesionService sesion)
{
    private Task AuditarAsync(string tipo, string detalle) =>
        bitacora.RegistrarAsync(tipo, sesion.UsuarioActual?.Id, sesion.UsuarioActual?.NumeroControl, detalle);

    /// <param name="incluirOcultos">El panel de la cafetería ve también los productos ocultos.</param>
    public async Task<List<Producto>> ObtenerTodosAsync(bool incluirOcultos = true)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        var consulta = db.Productos.AsNoTracking();
        if (!incluirOcultos) consulta = consulta.Where(p => p.Visible);
        return await consulta
            .OrderBy(p => p.Categoria)
            .ThenBy(p => p.Nombre)
            .ToListAsync();
    }

    public async Task<Producto?> ObtenerPorIdAsync(int id)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        return await db.Productos.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
    }

    /// <summary>RF-12: agrega un producto con su precio y cantidad disponible.</summary>
    public async Task<Producto> CrearAsync(Producto datos)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        await ValidarNombreUnicoAsync(db, datos.Nombre, idActual: null);

        var producto = datos.Copiar();
        producto.Id = 0;
        producto.Nombre = producto.Nombre.Trim();
        producto.Eliminado = false;
        producto.CreadoEn = DateTime.UtcNow;
        producto.ActualizadoEn = null;

        db.Productos.Add(producto);
        await db.SaveChangesAsync();
        await AuditarAsync(TipoEvento.ProductoCreado, $"{producto.Nombre} · ${producto.Precio:0.00} · {producto.CantidadDisponible} pzas");
        return producto;
    }

    /// <summary>RF-13: edita cualquier dato de un producto existente.</summary>
    public async Task<Producto> ActualizarAsync(Producto datos)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        var producto = await db.Productos.FirstOrDefaultAsync(p => p.Id == datos.Id)
            ?? throw new InvalidOperationException("El producto ya no existe.");

        await ValidarNombreUnicoAsync(db, datos.Nombre, idActual: datos.Id);

        producto.Nombre = datos.Nombre.Trim();
        producto.Descripcion = datos.Descripcion;
        producto.Categoria = datos.Categoria;
        producto.Precio = datos.Precio;
        producto.CantidadDisponible = datos.CantidadDisponible;
        producto.RequierePreparacion = datos.RequierePreparacion;
        producto.Visible = datos.Visible;
        producto.ImagenUrl = datos.ImagenUrl;
        producto.ActualizadoEn = DateTime.UtcNow;

        await db.SaveChangesAsync();
        await AuditarAsync(TipoEvento.ProductoEditado, $"{producto.Nombre} · ${producto.Precio:0.00} · {producto.CantidadDisponible} pzas");
        return producto;
    }

    /// <summary>
    /// RF-14: elimina un producto del menú. Es una eliminación lógica para que
    /// el historial de pedidos (RF-10) y los reportes (RF-15) no pierdan datos.
    /// </summary>
    public async Task EliminarAsync(int id)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        var producto = await db.Productos.FirstOrDefaultAsync(p => p.Id == id)
            ?? throw new InvalidOperationException("El producto ya no existe.");

        producto.Eliminado = true;
        producto.Visible = false;
        producto.ActualizadoEn = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await AuditarAsync(TipoEvento.ProductoEliminado, producto.Nombre);
    }

    private static async Task ValidarNombreUnicoAsync(CafeteriaDbContext db, string nombre, int? idActual)
    {
        var limpio = nombre.Trim();
        var minusculas = limpio.ToLower();
        // PostgreSQL compara textos distinguiendo mayúsculas; se compara en minúsculas.
        var existe = await db.Productos.AnyAsync(p => p.Nombre.ToLower() == minusculas && p.Id != (idActual ?? 0));
        if (existe)
            throw new InvalidOperationException($"Ya existe un producto llamado \"{limpio}\".");
    }
}
