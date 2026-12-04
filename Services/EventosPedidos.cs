namespace CafeteriaWeb.Services;

/// <summary>
/// Canal en memoria para avisar en tiempo real a las pantallas abiertas
/// (tablero de la cafetería, seguimiento del alumno y notificaciones).
/// Se registra como singleton: todos los circuitos de Blazor lo comparten.
/// Los suscriptores deben usar InvokeAsync y desuscribirse en Dispose.
/// </summary>
public class EventosPedidos
{
    /// <summary>Se creó o cambió de estado un pedido (argumento: id del pedido).</summary>
    public event Action<int>? PedidoActualizado;

    /// <summary>Un usuario tiene una notificación nueva (argumento: id del usuario).</summary>
    public event Action<int>? NotificacionNueva;

    /// <summary>El usuario abrió sus avisos (argumento: id del usuario); sirve para actualizar el contador.</summary>
    public event Action<int>? AvisosLeidos;

    public void PublicarAvisosLeidos(int usuarioId) => AvisosLeidos?.Invoke(usuarioId);

    public void PublicarPedido(int pedidoId) => PedidoActualizado?.Invoke(pedidoId);

    public void PublicarNotificacion(int usuarioId) => NotificacionNueva?.Invoke(usuarioId);
}
