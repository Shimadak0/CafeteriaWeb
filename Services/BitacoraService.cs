using CafeteriaWeb.Data;
using Microsoft.EntityFrameworkCore;

namespace CafeteriaWeb.Services;

/// <summary>Tipos de evento que se guardan en la bitácora de auditoría.</summary>
public static class TipoEvento
{
    public const string InicioSesion = "InicioSesion";
    public const string InicioFallido = "InicioFallido";
    public const string CuentaBloqueada = "CuentaBloqueada";
    public const string CierreSesion = "CierreSesion";
    public const string CierrePorInactividad = "CierrePorInactividad";
    public const string Registro = "Registro";
    public const string CambioPerfil = "CambioPerfil";
    public const string CambioContrasena = "CambioContrasena";
    public const string PedidoCreado = "PedidoCreado";
    public const string PedidoCancelado = "PedidoCancelado";
    public const string PedidoAvanzado = "PedidoAvanzado";
    public const string PedidoEntregado = "PedidoEntregado";
    public const string ProductoCreado = "ProductoCreado";
    public const string ProductoEditado = "ProductoEditado";
    public const string ProductoEliminado = "ProductoEliminado";
    public const string ReporteGenerado = "ReporteGenerado";

    public static string Describir(string tipo) => tipo switch
    {
        InicioSesion => "Inicio de sesión",
        InicioFallido => "Intento fallido de inicio de sesión",
        CuentaBloqueada => "Cuenta bloqueada temporalmente",
        CierreSesion => "Cierre de sesión",
        CierrePorInactividad => "Sesión cerrada por inactividad",
        Registro => "Registro de usuario",
        CambioPerfil => "Cambio de perfil",
        CambioContrasena => "Cambio de contraseña",
        PedidoCreado => "Pedido creado",
        PedidoCancelado => "Pedido cancelado",
        PedidoAvanzado => "Cambio de estado de pedido",
        PedidoEntregado => "Pedido entregado",
        ProductoCreado => "Producto agregado al menú",
        ProductoEditado => "Producto modificado",
        ProductoEliminado => "Producto eliminado",
        ReporteGenerado => "Reporte automático generado",
        _ => tipo
    };
}

/// <summary>Una fila de la bitácora (tabla "Bitacora").</summary>
public class RegistroBitacora
{
    public long Id { get; set; }
    public DateTime Fecha { get; set; }
    public string Tipo { get; set; } = string.Empty;
    public int? UsuarioId { get; set; }
    public string? NumeroControl { get; set; }
    public string? Detalle { get; set; }
    public string? Ip { get; set; }
}

public class ConteoEvento
{
    public string Tipo { get; set; } = string.Empty;
    public int Total { get; set; }
    public int Usuarios { get; set; }
}

/// <summary>Estadísticas de acceso de un periodo (RNF de mantenibilidad: reportes de acceso).</summary>
public record EstadisticasAcceso(int InicioSesion, int UsuariosDistintos, int IntentosFallidos, int Bloqueos, int Registros)
{
    public static readonly EstadisticasAcceso Vacias = new(0, 0, 0, 0, 0);
}

/// <summary>
/// RNF de seguridad "Registros de actividad": guarda en la base de datos (y en el log del servidor)
/// los accesos y las acciones importantes, para auditorías. Las consultas usan parámetros, nunca
/// texto concatenado, para evitar inyección SQL.
/// </summary>
public class BitacoraService(IDbContextFactory<CafeteriaDbContext> fabrica, ILogger<BitacoraService> log)
{
    public async Task RegistrarAsync(string tipo, int? usuarioId = null, string? numeroControl = null,
        string? detalle = null, string? ip = null)
    {
        log.LogInformation("[Bitácora] {Tipo} usuario={NumeroControl} {Detalle}", tipo, numeroControl, detalle);
        try
        {
            await using var db = await fabrica.CreateDbContextAsync();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "Bitacora" ("Tipo", "UsuarioId", "NumeroControl", "Detalle", "Ip")
                VALUES ({tipo}, {usuarioId}, {Recortar(numeroControl, 20)}, {Recortar(detalle, 500)}, {Recortar(ip, 64)})
                """);
        }
        catch (Exception ex)
        {
            // La bitácora nunca debe tumbar la operación del usuario.
            log.LogError(ex, "No se pudo guardar el evento {Tipo} en la bitácora", tipo);
        }
    }

    public async Task<List<RegistroBitacora>> ObtenerRecientesAsync(int cantidad = 100, string? tipo = null)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        return tipo is null
            ? await db.Database.SqlQuery<RegistroBitacora>($"""
                SELECT "Id", "Fecha", "Tipo", "UsuarioId", "NumeroControl", "Detalle", "Ip"
                FROM "Bitacora" ORDER BY "Fecha" DESC LIMIT {cantidad}
                """).ToListAsync()
            : await db.Database.SqlQuery<RegistroBitacora>($"""
                SELECT "Id", "Fecha", "Tipo", "UsuarioId", "NumeroControl", "Detalle", "Ip"
                FROM "Bitacora" WHERE "Tipo" = {tipo} ORDER BY "Fecha" DESC LIMIT {cantidad}
                """).ToListAsync();
    }

    public async Task<EstadisticasAcceso> EstadisticasAsync(DateOnly desde, DateOnly hasta)
    {
        var inicio = ZonaHoraria.InicioDelDiaUtc(desde);
        var fin = ZonaHoraria.InicioDelDiaUtc(hasta.AddDays(1));
        try
        {
            await using var db = await fabrica.CreateDbContextAsync();
            var filas = await db.Database.SqlQuery<ConteoEvento>($"""
                SELECT "Tipo", COUNT(*)::int AS "Total", COUNT(DISTINCT "UsuarioId")::int AS "Usuarios"
                FROM "Bitacora"
                WHERE "Fecha" >= {inicio} AND "Fecha" < {fin}
                GROUP BY "Tipo"
                """).ToListAsync();

            int Total(string t) => filas.FirstOrDefault(f => f.Tipo == t)?.Total ?? 0;
            var inicios = filas.FirstOrDefault(f => f.Tipo == TipoEvento.InicioSesion);
            return new EstadisticasAcceso(
                inicios?.Total ?? 0,
                inicios?.Usuarios ?? 0,
                Total(TipoEvento.InicioFallido),
                Total(TipoEvento.CuentaBloqueada),
                Total(TipoEvento.Registro));
        }
        catch (Exception ex)
        {
            log.LogError(ex, "No se pudieron calcular las estadísticas de acceso");
            return EstadisticasAcceso.Vacias;
        }
    }

    private static string? Recortar(string? texto, int maximo) =>
        texto is null ? null : texto.Length <= maximo ? texto : texto[..maximo];
}
