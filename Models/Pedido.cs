using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;

namespace CafeteriaWeb.Models;

public enum EstadoPedido
{
    Pendiente,
    EnPreparacion,
    Listo,
    Entregado,
    Cancelado
}

/// <summary>
/// Pedido de un usuario (RF-07). Se recoge en el mostrador con su folio único.
/// </summary>
public class Pedido
{
    public int Id { get; set; }

    /// <summary>Folio único de recolección, por ejemplo CAF-0427.</summary>
    [Required, StringLength(40)]
    public string Folio { get; set; } = string.Empty;

    public int UsuarioId { get; set; }
    public Usuario? Usuario { get; set; }

    public EstadoPedido Estado { get; set; } = EstadoPedido.Pendiente;

    [Precision(10, 2)]
    public decimal Total { get; set; }

    [StringLength(200)]
    public string? Notas { get; set; }

    /// <summary>Verdadero si al menos un producto requiere preparación (se imprime comanda).</summary>
    public bool RequiereCocina { get; set; }

    public DateTime CreadoEn { get; set; } = DateTime.UtcNow;
    public DateTime? ActualizadoEn { get; set; }
    public DateTime? EntregadoEn { get; set; }
    public DateTime? CanceladoEn { get; set; }

    public List<DetallePedido> Detalles { get; set; } = new();

    public bool EstaActivo => Estado is EstadoPedido.Pendiente or EstadoPedido.EnPreparacion or EstadoPedido.Listo;

    public static string NombreEstado(EstadoPedido estado) => estado switch
    {
        EstadoPedido.Pendiente => "Pendiente",
        EstadoPedido.EnPreparacion => "En preparación",
        EstadoPedido.Listo => "Listo para recoger",
        EstadoPedido.Entregado => "Entregado",
        EstadoPedido.Cancelado => "Cancelado",
        _ => estado.ToString()
    };
}

/// <summary>Renglón de un pedido. Guarda nombre y precio del momento de la compra.</summary>
public class DetallePedido
{
    public int Id { get; set; }

    public int PedidoId { get; set; }
    public Pedido? Pedido { get; set; }

    public int ProductoId { get; set; }

    [Required, StringLength(80)]
    public string NombreProducto { get; set; } = string.Empty;

    [Precision(8, 2)]
    public decimal PrecioUnitario { get; set; }

    public int Cantidad { get; set; }

    public decimal Subtotal => PrecioUnitario * Cantidad;
}
