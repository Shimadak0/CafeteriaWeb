using System.Collections.Concurrent;

namespace CafeteriaWeb.Services;

/// <summary>
/// RNF de seguridad: tras varios intentos fallidos seguidos, bloquea temporalmente
/// ese número de control para frenar ataques de fuerza bruta a las contraseñas.
/// </summary>
public class ProteccionAcceso
{
    public const int IntentosPermitidos = 5;
    public static readonly TimeSpan Ventana = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan Bloqueo = TimeSpan.FromMinutes(5);

    private sealed class Registro
    {
        public int Fallos;
        public DateTime PrimerFallo;
        public DateTime? BloqueadoHasta;
    }

    private readonly ConcurrentDictionary<string, Registro> registros = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Minutos que faltan para desbloquear, o null si puede intentarlo.</summary>
    public int? MinutosBloqueado(string numeroControl)
    {
        if (!registros.TryGetValue(Clave(numeroControl), out var r)) return null;
        lock (r)
        {
            if (r.BloqueadoHasta is { } hasta && hasta > DateTime.UtcNow)
                return (int)Math.Ceiling((hasta - DateTime.UtcNow).TotalMinutes);
            return null;
        }
    }

    /// <summary>Anota un fallo. Devuelve true si con este fallo la cuenta queda bloqueada.</summary>
    public bool RegistrarFallo(string numeroControl)
    {
        var r = registros.GetOrAdd(Clave(numeroControl), _ => new Registro());
        lock (r)
        {
            var ahora = DateTime.UtcNow;
            if (r.Fallos == 0 || ahora - r.PrimerFallo > Ventana)
            {
                r.Fallos = 0;
                r.PrimerFallo = ahora;
            }
            r.Fallos++;
            if (r.Fallos >= IntentosPermitidos)
            {
                r.BloqueadoHasta = ahora + Bloqueo;
                r.Fallos = 0;
                return true;
            }
            return false;
        }
    }

    public void RegistrarExito(string numeroControl) => registros.TryRemove(Clave(numeroControl), out _);

    private static string Clave(string? numeroControl) => (numeroControl ?? string.Empty).Trim();
}
