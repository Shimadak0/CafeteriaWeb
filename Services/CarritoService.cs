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
}
