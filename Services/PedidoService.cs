using CafeteriaWeb.Data;
using CafeteriaWeb.Models;
using Microsoft.EntityFrameworkCore;

namespace CafeteriaWeb.Services;

public record ProductoSolicitado(int ProductoId, int Cantidad);

/// <summary>
/// Ciclo de vida de los pedidos:
/// RF-07 Realizar pedido, RF-09 Cancelar pedido, RF-10 Historial,
/// RF-11 Notificaciones y RF-16 Consultar pedidos pendientes.
/// </summary>
public class PedidoService(
    IDbContextFactory<CafeteriaDbContext> fabrica,
    EventosPedidos eventos,
    BitacoraService bitacora,
    SesionService sesion,
    ILogger<PedidoService> log)
{
    private Task AuditarAsync(string tipo, string detalle) =>
        bitacora.RegistrarAsync(tipo, sesion.UsuarioActual?.Id, sesion.UsuarioActual?.NumeroControl, detalle);

    /// <summary>
    /// RF-07: reserva los productos, genera el folio único y deja el pedido pendiente
    /// de pago en mostrador. Si algún producto ya no alcanza, no se guarda nada.
    /// </summary>
    public async Task<Pedido> CrearAsync(int usuarioId, IReadOnlyList<ProductoSolicitado> solicitados, string? notas)
    {
        if (solicitados.Count == 0)
            throw new InvalidOperationException("Tu carrito está vacío.");
        if (solicitados.Any(s => s.Cantidad <= 0 || s.Cantidad > CarritoService.MaximoPorProducto))
            throw new InvalidOperationException($"Cada producto debe tener entre 1 y {CarritoService.MaximoPorProducto} piezas.");

        var agrupados = solicitados
            .GroupBy(s => s.ProductoId)
            .Select(g => new ProductoSolicitado(g.Key, g.Sum(x => x.Cantidad)))
            .ToList();

        await using var db = await fabrica.CreateDbContextAsync();
        await using var transaccion = await db.Database.BeginTransactionAsync();

        var ids = agrupados.Select(s => s.ProductoId).ToList();
        var catalogo = await db.Productos.AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id);

        var pedido = new Pedido
        {
            UsuarioId = usuarioId,
            Folio = "TMP-" + Guid.NewGuid().ToString("N"),
            Estado = EstadoPedido.Pendiente,
            Notas = string.IsNullOrWhiteSpace(notas) ? null : notas.Trim(),
            CreadoEn = DateTime.UtcNow
        };

        foreach (var solicitado in agrupados)
        {
            if (!catalogo.TryGetValue(solicitado.ProductoId, out var producto) || !producto.Visible)
                throw new InvalidOperationException("Uno de los productos ya no está disponible en el menú. Revisa tu carrito.");

            // Reserva atómica: solo descuenta si todavía hay existencias suficientes.
            var cantidad = solicitado.Cantidad;
            var reservados = await db.Productos
                .Where(p => p.Id == producto.Id && p.CantidadDisponible >= cantidad)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.CantidadDisponible, p => p.CantidadDisponible - cantidad));

            if (reservados == 0)
                throw new InvalidOperationException($"Ya no hay suficientes \"{producto.Nombre}\". Ajusta la cantidad en tu carrito.");

            pedido.Detalles.Add(new DetallePedido
            {
                ProductoId = producto.Id,
                NombreProducto = producto.Nombre,
                PrecioUnitario = producto.Precio,
                Cantidad = cantidad
            });
            if (producto.RequierePreparacion) pedido.RequiereCocina = true;
        }

        pedido.Total = pedido.Detalles.Sum(d => d.PrecioUnitario * d.Cantidad);
        db.Pedidos.Add(pedido);
        await db.SaveChangesAsync();

        pedido.Folio = $"CAF-{pedido.Id:D4}";
        await db.SaveChangesAsync();
        await transaccion.CommitAsync();

        log.LogInformation("Pedido {Folio} creado por el usuario {UsuarioId} por {Total}", pedido.Folio, usuarioId, pedido.Total);
        await AuditarAsync(TipoEvento.PedidoCreado, $"{pedido.Folio} por {pedido.Total:0.00}");
        eventos.PublicarPedido(pedido.Id);
        return pedido;
    }

    public async Task<Pedido?> ObtenerAsync(int pedidoId)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        return await db.Pedidos.AsNoTracking()
            .Include(p => p.Detalles)
            .Include(p => p.Usuario)
            .FirstOrDefaultAsync(p => p.Id == pedidoId);
    }

    /// <summary>RF-10: pedidos del usuario, del más reciente al más antiguo.</summary>
    public async Task<List<Pedido>> ObtenerDeUsuarioAsync(int usuarioId)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        return await db.Pedidos.AsNoTracking()
            .Include(p => p.Detalles)
            .Where(p => p.UsuarioId == usuarioId)
            .OrderByDescending(p => p.CreadoEn)
            .Take(100)
            .ToListAsync();
    }

    /// <summary>RF-16: pedidos pendientes, en preparación y listos.</summary>
    public async Task<List<Pedido>> ObtenerActivosAsync()
    {
        await using var db = await fabrica.CreateDbContextAsync();
        return await db.Pedidos.AsNoTracking()
            .Include(p => p.Detalles)
            .Include(p => p.Usuario)
            .Where(p => p.Estado == EstadoPedido.Pendiente
                     || p.Estado == EstadoPedido.EnPreparacion
                     || p.Estado == EstadoPedido.Listo)
            .OrderBy(p => p.CreadoEn)
            .ToListAsync();
    }

    /// <summary>RF-09: el usuario cancela su pedido mientras siga pendiente; se liberan los productos.</summary>
    public async Task CancelarAsync(int pedidoId, int usuarioId)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        await using var transaccion = await db.Database.BeginTransactionAsync();

        var pedido = await db.Pedidos.AsNoTracking()
            .Include(p => p.Detalles)
            .FirstOrDefaultAsync(p => p.Id == pedidoId && p.UsuarioId == usuarioId)
            ?? throw new InvalidOperationException("No encontramos ese pedido.");

        var ahora = DateTime.UtcNow;
        var cambiados = await db.Pedidos
            .Where(p => p.Id == pedidoId && p.Estado == EstadoPedido.Pendiente)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.Estado, EstadoPedido.Cancelado)
                .SetProperty(p => p.CanceladoEn, ahora)
                .SetProperty(p => p.ActualizadoEn, ahora));

        if (cambiados == 0)
            throw new InvalidOperationException("Solo puedes cancelar mientras el pedido esté pendiente. La cafetería ya comenzó a prepararlo.");

        foreach (var detalle in pedido.Detalles)
        {
            var productoId = detalle.ProductoId;
            var cantidad = detalle.Cantidad;
            await db.Productos.IgnoreQueryFilters()
                .Where(p => p.Id == productoId)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.CantidadDisponible, p => p.CantidadDisponible + cantidad));
        }

        await transaccion.CommitAsync();
        log.LogInformation("Pedido {Folio} cancelado por el usuario {UsuarioId}", pedido.Folio, usuarioId);
        await AuditarAsync(TipoEvento.PedidoCancelado, pedido.Folio);
        eventos.PublicarPedido(pedidoId);
    }

    /// <summary>RF-16: Pendiente → En preparación → Listo. Avisa al usuario (RF-11).</summary>
    public async Task AvanzarAsync(int pedidoId)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        var pedido = await db.Pedidos.AsNoTracking().FirstOrDefaultAsync(p => p.Id == pedidoId)
            ?? throw new InvalidOperationException("No encontramos ese pedido.");

        var actual = pedido.Estado;
        var siguiente = actual switch
        {
            EstadoPedido.Pendiente => EstadoPedido.EnPreparacion,
            EstadoPedido.EnPreparacion => EstadoPedido.Listo,
            EstadoPedido.Listo => throw new InvalidOperationException("Para entregar, valida el folio del pedido."),
            _ => throw new InvalidOperationException("Este pedido ya no se puede modificar.")
        };

        var ahora = DateTime.UtcNow;
        var cambiados = await db.Pedidos
            .Where(p => p.Id == pedidoId && p.Estado == actual)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.Estado, siguiente)
                .SetProperty(p => p.ActualizadoEn, ahora));

        if (cambiados == 0)
            throw new InvalidOperationException("El pedido cambió mientras tanto (por ejemplo, el usuario lo canceló). Se actualizó el tablero.");

        var avisado = siguiente == EstadoPedido.EnPreparacion
            ? await NotificarAsync(db, pedido.UsuarioId, pedido.Id, $"Tu pedido {pedido.Folio} está en preparación", "La cafetería ya comenzó a preparar tu pedido.")
            : await NotificarAsync(db, pedido.UsuarioId, pedido.Id, $"¡Tu pedido {pedido.Folio} está listo!", "Pasa al mostrador y muestra tu folio para recogerlo.");

        log.LogInformation("Pedido {Folio}: {Anterior} → {Siguiente}", pedido.Folio, actual, siguiente);
        await AuditarAsync(TipoEvento.PedidoAvanzado, $"{pedido.Folio}: {Pedido.NombreEstado(actual)} → {Pedido.NombreEstado(siguiente)}");
        eventos.PublicarPedido(pedidoId);
        if (avisado) eventos.PublicarNotificacion(pedido.UsuarioId);
    }

    /// <summary>
    /// Entrega en mostrador: la validación del folio es obligatoria (restricción del ERS).
    /// Acepta "CAF-0427", "caf-0427" o solo "427".
    /// </summary>
    public async Task<Pedido> EntregarPorFolioAsync(string folioEscrito)
    {
        var folio = NormalizarFolio(folioEscrito);
        if (folio is null)
            throw new InvalidOperationException("Escribe un folio válido, por ejemplo CAF-0427.");

        await using var db = await fabrica.CreateDbContextAsync();
        var pedido = await db.Pedidos.AsNoTracking().FirstOrDefaultAsync(p => p.Folio == folio)
            ?? throw new InvalidOperationException($"No existe ningún pedido con el folio {folio}.");

        if (pedido.Estado != EstadoPedido.Listo)
        {
            throw new InvalidOperationException(pedido.Estado switch
            {
                EstadoPedido.Entregado => $"El pedido {folio} ya fue entregado.",
                EstadoPedido.Cancelado => $"El pedido {folio} fue cancelado.",
                _ => $"El pedido {folio} todavía no está listo ({Pedido.NombreEstado(pedido.Estado)})."
            });
        }

        var ahora = DateTime.UtcNow;
        var cambiados = await db.Pedidos
            .Where(p => p.Id == pedido.Id && p.Estado == EstadoPedido.Listo)
            .ExecuteUpdateAsync(s => s
                .SetProperty(p => p.Estado, EstadoPedido.Entregado)
                .SetProperty(p => p.EntregadoEn, ahora)
                .SetProperty(p => p.ActualizadoEn, ahora));

        if (cambiados == 0)
            throw new InvalidOperationException($"El pedido {folio} cambió mientras tanto. Intenta de nuevo.");

        log.LogInformation("Pedido {Folio} entregado en mostrador", folio);
        await AuditarAsync(TipoEvento.PedidoEntregado, folio);
        eventos.PublicarPedido(pedido.Id);
        pedido.Estado = EstadoPedido.Entregado;
        pedido.EntregadoEn = ahora;
        return pedido;
    }

    public static string? NormalizarFolio(string? texto)
    {
        if (string.IsNullOrWhiteSpace(texto)) return null;
        var limpio = texto.Trim().ToUpperInvariant().Replace(" ", string.Empty);
        if (limpio.StartsWith("CAF-")) limpio = limpio[4..];
        else if (limpio.StartsWith("CAF")) limpio = limpio[3..];
        return int.TryParse(limpio, out var numero) && numero > 0 ? $"CAF-{numero:D4}" : null;
    }

    private static async Task<bool> NotificarAsync(CafeteriaDbContext db, int usuarioId, int pedidoId, string titulo, string mensaje)
    {
        var quiereAvisos = await db.Usuarios
            .Where(u => u.Id == usuarioId)
            .Select(u => u.RecibirNotificaciones)
            .FirstOrDefaultAsync();
        if (!quiereAvisos) return false;

        db.Notificaciones.Add(new Notificacion
        {
            UsuarioId = usuarioId,
            PedidoId = pedidoId,
            Titulo = titulo,
            Mensaje = mensaje,
            CreadoEn = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        return true;
    }
}
