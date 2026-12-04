namespace CafeteriaWeb.Services;

/// <summary>
/// La base de datos guarda fechas en UTC; la cafetería opera en hora del centro de México.
/// </summary>
public static class ZonaHoraria
{
    private static readonly TimeZoneInfo Mexico = Buscar();

    private static TimeZoneInfo Buscar()
    {
        foreach (var id in new[] { "America/Mexico_City", "Central Standard Time (Mexico)" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        return TimeZoneInfo.CreateCustomTimeZone("CST-MX", TimeSpan.FromHours(-6), "Hora del centro", "Hora del centro");
    }

    public static DateTime ALocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Mexico);

    /// <summary>Inicio del día local indicado, expresado en UTC.</summary>
    public static DateTime InicioDelDiaUtc(DateOnly dia) =>
        TimeZoneInfo.ConvertTimeToUtc(dia.ToDateTime(TimeOnly.MinValue), Mexico);

    public static DateOnly Hoy() => DateOnly.FromDateTime(ALocal(DateTime.UtcNow));

    public static string Formatear(DateTime utc, string formato = "dd/MM/yyyy HH:mm") =>
        ALocal(utc).ToString(formato, new System.Globalization.CultureInfo("es-MX"));
}
