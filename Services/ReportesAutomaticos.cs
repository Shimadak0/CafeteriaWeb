using CafeteriaWeb.Data;
using Microsoft.EntityFrameworkCore;

namespace CafeteriaWeb.Services;

/// <summary>Reporte guardado por el generador automático (tabla "ReportesGenerados").</summary>
public class ReporteGuardado
{
    public int Id { get; set; }
    public string Periodo { get; set; } = string.Empty; // "Semanal" o "Mensual"
    public DateOnly Desde { get; set; }
    public DateOnly Hasta { get; set; }
    public DateTime GeneradoEn { get; set; }
}

public class ArchivoReporte
{
    public byte[] Pdf { get; set; } = Array.Empty<byte>();
}

/// <summary>Consulta y guarda los reportes automáticos.</summary>
public class ReportesGuardadosService(IDbContextFactory<CafeteriaDbContext> fabrica)
{
    public const string Semanal = "Semanal";
    public const string Mensual = "Mensual";

    public async Task<List<ReporteGuardado>> ObtenerAsync(int cantidad = 24)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        return await db.Database.SqlQuery<ReporteGuardado>($"""
            SELECT "Id", "Periodo", "Desde", "Hasta", "GeneradoEn"
            FROM "ReportesGenerados" ORDER BY "Desde" DESC, "Periodo" LIMIT {cantidad}
            """).ToListAsync();
    }

    public async Task<byte[]?> ObtenerPdfAsync(int id)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        var filas = await db.Database.SqlQuery<ArchivoReporte>($"""
            SELECT "Pdf" FROM "ReportesGenerados" WHERE "Id" = {id}
            """).ToListAsync();
        return filas.FirstOrDefault()?.Pdf;
    }

    public async Task<bool> ExisteAsync(string periodo, DateOnly desde)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        var filas = await db.Database.SqlQuery<int>($"""
            SELECT COUNT(*)::int AS "Value" FROM "ReportesGenerados" WHERE "Periodo" = {periodo} AND "Desde" = {desde}
            """).ToListAsync();
        return filas.FirstOrDefault() > 0;
    }

    public async Task GuardarAsync(string periodo, DateOnly desde, DateOnly hasta, byte[] pdf)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "ReportesGenerados" ("Periodo", "Desde", "Hasta", "Pdf")
            VALUES ({periodo}, {desde}, {hasta}, {pdf})
            ON CONFLICT ("Periodo", "Desde") DO NOTHING
            """);
    }
}

/// <summary>
/// RNF de mantenibilidad "Generación de reportes automáticos": cada hora revisa si ya existe el
/// reporte de la semana pasada (lunes a domingo) y del mes pasado; si falta, lo genera en PDF con
/// las ventas y las estadísticas de acceso y lo guarda para que el personal lo descargue.
/// </summary>
public class GeneradorReportesAutomaticos(IServiceProvider servicios, ILogger<GeneradorReportesAutomaticos> log)
    : BackgroundService
{
    private static readonly TimeSpan Intervalo = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken detener)
    {
        // Deja que la aplicación termine de arrancar antes de la primera revisión.
        try { await Task.Delay(TimeSpan.FromSeconds(30), detener); }
        catch (OperationCanceledException) { return; }

        using var temporizador = new PeriodicTimer(Intervalo);
        do
        {
            try
            {
                await RevisarAsync();
            }
            catch (Exception ex)
            {
                log.LogError(ex, "Falló la generación automática de reportes");
            }
        }
        while (await EsperarAsync(temporizador, detener));
    }

    private static async Task<bool> EsperarAsync(PeriodicTimer temporizador, CancellationToken detener)
    {
        try { return await temporizador.WaitForNextTickAsync(detener); }
        catch (OperationCanceledException) { return false; }
    }

    public async Task RevisarAsync()
    {
        var hoy = ZonaHoraria.Hoy();

        // Semana pasada completa: de lunes a domingo.
        var diasDesdeLunes = ((int)hoy.DayOfWeek + 6) % 7;
        var lunesActual = hoy.AddDays(-diasDesdeLunes);
        await GenerarSiFaltaAsync(ReportesGuardadosService.Semanal, lunesActual.AddDays(-7), lunesActual.AddDays(-1));

        // Mes pasado completo.
        var inicioMesActual = new DateOnly(hoy.Year, hoy.Month, 1);
        await GenerarSiFaltaAsync(ReportesGuardadosService.Mensual, inicioMesActual.AddMonths(-1), inicioMesActual.AddDays(-1));
    }

    private async Task GenerarSiFaltaAsync(string periodo, DateOnly desde, DateOnly hasta)
    {
        using var alcance = servicios.CreateScope();
        var guardados = alcance.ServiceProvider.GetRequiredService<ReportesGuardadosService>();
        if (await guardados.ExisteAsync(periodo, desde)) return;

        var ventas = await alcance.ServiceProvider.GetRequiredService<ReporteService>().GenerarAsync(desde, hasta);
        var bitacora = alcance.ServiceProvider.GetRequiredService<BitacoraService>();
        var accesos = await bitacora.EstadisticasAsync(desde, hasta);

        var pdf = ReportePdf.Generar(ventas, accesos, $"Reporte {periodo.ToLowerInvariant()} automático");
        await guardados.GuardarAsync(periodo, desde, hasta, pdf);
        await bitacora.RegistrarAsync(TipoEvento.ReporteGenerado, detalle: $"{periodo} {desde:dd/MM/yyyy}–{hasta:dd/MM/yyyy}");
        log.LogInformation("Reporte {Periodo} generado: {Desde} a {Hasta}", periodo, desde, hasta);
    }
}
