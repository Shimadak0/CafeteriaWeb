using CafeteriaWeb.Data;
using CafeteriaWeb.Models;
using Microsoft.EntityFrameworkCore;

namespace CafeteriaWeb.Services;

public record VentaDia(DateOnly Dia, decimal Total, int Pedidos);

public record ProductoVendido(string Nombre, int Unidades, decimal Importe);

public record ReporteVentas(
    DateOnly Desde,
    DateOnly Hasta,
    decimal VentasTotales,
    int PedidosEntregados,
    decimal TicketPromedio,
    int PedidosCancelados,
    List<VentaDia> PorDia,
    List<ProductoVendido> MasVendidos);

/// <summary>
/// RF-15: ventas de un periodo. Cuenta como venta todo pedido entregado
/// (el pago se hace en el mostrador al recoger).
/// </summary>
public class ReporteService(IDbContextFactory<CafeteriaDbContext> fabrica)
{
    public const int MaximoDias = 366;

    public async Task<ReporteVentas> GenerarAsync(DateOnly desde, DateOnly hasta)
    {
        if (hasta < desde) (desde, hasta) = (hasta, desde);
        if (hasta.DayNumber - desde.DayNumber >= MaximoDias)
            throw new InvalidOperationException("El periodo del reporte no puede pasar de un año.");

        var inicio = ZonaHoraria.InicioDelDiaUtc(desde);
        var fin = ZonaHoraria.InicioDelDiaUtc(hasta.AddDays(1));

        await using var db = await fabrica.CreateDbContextAsync();

        var entregados = await db.Pedidos.AsNoTracking()
            .Include(p => p.Detalles)
            .Where(p => p.Estado == EstadoPedido.Entregado && p.EntregadoEn >= inicio && p.EntregadoEn < fin)
            .ToListAsync();

        var cancelados = await db.Pedidos
            .CountAsync(p => p.Estado == EstadoPedido.Cancelado && p.CanceladoEn >= inicio && p.CanceladoEn < fin);

        var porDia = new List<VentaDia>();
        for (var dia = desde; dia <= hasta; dia = dia.AddDays(1))
        {
            var delDia = entregados.Where(p => DateOnly.FromDateTime(ZonaHoraria.ALocal(p.EntregadoEn!.Value)) == dia).ToList();
            porDia.Add(new VentaDia(dia, delDia.Sum(p => p.Total), delDia.Count));
        }

        var masVendidos = entregados
            .SelectMany(p => p.Detalles)
            .GroupBy(d => d.NombreProducto)
            .Select(g => new ProductoVendido(g.Key, g.Sum(d => d.Cantidad), g.Sum(d => d.PrecioUnitario * d.Cantidad)))
            .OrderByDescending(p => p.Unidades)
            .ThenByDescending(p => p.Importe)
            .Take(5)
            .ToList();

        var total = entregados.Sum(p => p.Total);
        var ticket = entregados.Count == 0 ? 0m : Math.Round(total / entregados.Count, 2);

        return new ReporteVentas(desde, hasta, total, entregados.Count, ticket, cancelados, porDia, masVendidos);
    }
}
