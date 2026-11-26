using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace CafeteriaWeb.Models;

public enum CategoriaProducto
{
    Desayunos,
    Comidas,
    Bebidas,
    Snacks
}

/// <summary>
/// Producto del menú de la cafetería (RF-12, RF-13, RF-14).
/// </summary>
public class Producto
{
    public int Id { get; set; }

    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(80, ErrorMessage = "El nombre no puede pasar de 80 caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(200, ErrorMessage = "La descripción no puede pasar de 200 caracteres.")]
    public string? Descripcion { get; set; }

    public CategoriaProducto Categoria { get; set; } = CategoriaProducto.Desayunos;

    [Precision(8, 2)]
    [Range(typeof(decimal), "0.01", "10000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true,
        ErrorMessage = "El precio debe ser mayor a 0.")]
    public decimal Precio { get; set; }

    [Range(0, 10000, ErrorMessage = "La cantidad disponible no puede ser negativa.")]
    public int CantidadDisponible { get; set; }

    /// <summary>Si es verdadero, al pedirlo se genera una comanda para cocina.</summary>
    public bool RequierePreparacion { get; set; } = true;

    /// <summary>Permite ocultar un producto del menú sin eliminarlo.</summary>
    public bool Visible { get; set; } = true;

    [StringLength(260)]
    public string? ImagenUrl { get; set; }

    /// <summary>
    /// Eliminación lógica: el producto desaparece del menú, pero los pedidos
    /// anteriores conservan su registro.
    /// </summary>
    public bool Eliminado { get; set; }

    public DateTime CreadoEn { get; set; } = DateTime.UtcNow;

    public DateTime? ActualizadoEn { get; set; }

    public bool Agotado => CantidadDisponible == 0;

    public Producto Copiar() => (Producto)MemberwiseClone();
}
