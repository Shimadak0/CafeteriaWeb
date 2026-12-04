using CafeteriaWeb.Data;
using CafeteriaWeb.Models;
using Microsoft.EntityFrameworkCore;

namespace CafeteriaWeb.Services;

/// <summary>RF-11: consulta de avisos del usuario.</summary>
public class NotificacionService(IDbContextFactory<CafeteriaDbContext> fabrica)
{
    public async Task<List<Notificacion>> ObtenerRecientesAsync(int usuarioId, int cantidad = 10)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        return await db.Notificaciones.AsNoTracking()
            .Where(n => n.UsuarioId == usuarioId)
            .OrderByDescending(n => n.CreadoEn)
            .Take(cantidad)
            .ToListAsync();
    }

    public async Task<int> ContarNoLeidasAsync(int usuarioId)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        return await db.Notificaciones.CountAsync(n => n.UsuarioId == usuarioId && !n.Leida);
    }

    public async Task MarcarTodasLeidasAsync(int usuarioId)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        await db.Notificaciones
            .Where(n => n.UsuarioId == usuarioId && !n.Leida)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.Leida, true));
    }
}
