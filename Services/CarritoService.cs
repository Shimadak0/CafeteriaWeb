using System.Text.Json;
using CafeteriaWeb.Models;

namespace CafeteriaWeb.Services;

public class ElementoCarrito
{
    public int ProductoId { get; init; }
    public string Nombre { get; init; } = string.Empty;
    public decimal Precio { get; init; }
    public string? ImagenUrl { get; init; }
    public int Maximo { get; set; }
    public int Cantidad { get; set; }
    public decimal Subtotal => Precio * Cantidad;
}

/// <summary>Copia del carrito que se guarda en el navegador (solo ids y cantidades).</summary>
public record CarritoGuardado(List<CarritoGuardado.Linea> Lineas, string? Notas, DateTime GuardadoEn)
{
    public record Linea(int ProductoId, int Cantidad);
}

/// <summary>
/// Carrito del usuario en esta pestaña (RF-05 crear sección del carrito,
/// RF-06 agregar productos, RF-08 modificar antes de pagar).
/// Vive en el circuito de Blazor, así que sobrevive a cortes breves de conexión.
/// </summary>
public class CarritoService
{
    public const int MaximoPorProducto = 10;

    private readonly List<ElementoCarrito> elementos = new();

    public IReadOnlyList<ElementoCarrito> Elementos => elementos;

    public string? Notas { get; set; }

    public int TotalPiezas => elementos.Sum(e => e.Cantidad);

    public decimal Total => elementos.Sum(e => e.Subtotal);

    public bool EstaVacio => elementos.Count == 0;

    public event Action? Cambio;

    /// <summary>Agrega una pieza del producto. Devuelve falso si ya no hay existencias suficientes.</summary>
    public bool Agregar(Producto producto)
    {
        if (!producto.Visible || producto.Agotado) return false;

        var maximo = Math.Min(producto.CantidadDisponible, MaximoPorProducto);
        var existente = elementos.FirstOrDefault(e => e.ProductoId == producto.Id);
        if (existente is null)
        {
            elementos.Add(new ElementoCarrito
            {
                ProductoId = producto.Id,
                Nombre = producto.Nombre,
                Precio = producto.Precio,
                ImagenUrl = producto.ImagenUrl,
                Maximo = maximo,
                Cantidad = 1
            });
        }
        else
        {
            existente.Maximo = maximo;
            if (existente.Cantidad >= maximo) return false;
            existente.Cantidad++;
        }
        Cambio?.Invoke();
        return true;
    }

    public void CambiarCantidad(int productoId, int cantidad)
    {
        var elemento = elementos.FirstOrDefault(e => e.ProductoId == productoId);
        if (elemento is null) return;

        if (cantidad <= 0)
            elementos.Remove(elemento);
        else
            elemento.Cantidad = Math.Min(cantidad, Math.Max(1, elemento.Maximo));
        Cambio?.Invoke();
    }

    public void Quitar(int productoId) => CambiarCantidad(productoId, 0);

    public int CantidadDe(int productoId) => elementos.FirstOrDefault(e => e.ProductoId == productoId)?.Cantidad ?? 0;

    public void Vaciar()
    {
        elementos.Clear();
        Notas = null;
        Cambio?.Invoke();
    }

    /// <summary>Cuánto tiempo se conserva en el navegador un carrito sin confirmar.</summary>
    public static readonly TimeSpan VigenciaGuardado = TimeSpan.FromHours(2);

    /// <summary>
    /// RNF de fiabilidad: JSON con el contenido del carrito para guardarlo en el navegador,
    /// o null si está vacío. Precios y nombres no se guardan: se vuelven a leer de la base de datos.
    /// </summary>
    public string? Serializar() => EstaVacio && string.IsNullOrWhiteSpace(Notas)
        ? null
        : JsonSerializer.Serialize(new CarritoGuardado(
            elementos.Select(e => new CarritoGuardado.Linea(e.ProductoId, e.Cantidad)).ToList(), Notas, DateTime.UtcNow));

    /// <summary>Restaura un carrito guardado, validando cada producto contra el menú actual.</summary>
    public async Task<bool> RestaurarAsync(string? json, ProductoService productos)
    {
        if (!EstaVacio || string.IsNullOrWhiteSpace(json)) return false;

        CarritoGuardado? guardado;
        try { guardado = JsonSerializer.Deserialize<CarritoGuardado>(json); }
        catch (JsonException) { return false; }
        if (guardado is null || DateTime.UtcNow - guardado.GuardadoEn > VigenciaGuardado) return false;

        foreach (var linea in guardado.Lineas.Take(30))
        {
            var producto = await productos.ObtenerPorIdAsync(linea.ProductoId);
            if (producto is null || !producto.Visible || producto.Agotado) continue;
            var maximo = Math.Min(producto.CantidadDisponible, MaximoPorProducto);
            elementos.Add(new ElementoCarrito
            {
                ProductoId = producto.Id,
                Nombre = producto.Nombre,
                Precio = producto.Precio,
                ImagenUrl = producto.ImagenUrl,
                Maximo = maximo,
                Cantidad = Math.Clamp(linea.Cantidad, 1, Math.Max(1, maximo))
            });
        }
        Notas = guardado.Notas;
        Cambio?.Invoke();
        return elementos.Count > 0;
    }
}
