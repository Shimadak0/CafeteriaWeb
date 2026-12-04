using System.ComponentModel.DataAnnotations;

namespace CafeteriaWeb.Models;

/// <summary>Aviso al usuario sobre el estado de su pedido (RF-11).</summary>
public class Notificacion
{
    public int Id { get; set; }

    public int UsuarioId { get; set; }

    public int? PedidoId { get; set; }

    [Required, StringLength(120)]
    public string Titulo { get; set; } = string.Empty;

    [StringLength(300)]
    public string? Mensaje { get; set; }

    public bool Leida { get; set; }

    public DateTime CreadoEn { get; set; } = DateTime.UtcNow;
}
