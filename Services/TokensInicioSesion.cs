using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace CafeteriaWeb.Services;

/// <summary>
/// Puente entre la pantalla de inicio de sesión (interactiva) y el endpoint que
/// crea la cookie de autenticación. Blazor Server no puede escribir cookies desde
/// el circuito, así que la página genera un token de un solo uso (válido 1 minuto)
/// y redirige a /cuenta/entrar?token=..., que firma la cookie.
/// </summary>
public class TokensInicioSesion
{
    private static readonly TimeSpan Vigencia = TimeSpan.FromMinutes(1);
    private readonly ConcurrentDictionary<string, (int UsuarioId, DateTime Expira)> tokens = new();

    public string Crear(int usuarioId)
    {
        Limpiar();
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        tokens[token] = (usuarioId, DateTime.UtcNow.Add(Vigencia));
        return token;
    }

    /// <summary>Devuelve el usuario del token y lo invalida. Nulo si no existe o ya expiró.</summary>
    public int? Consumir(string? token)
    {
        if (string.IsNullOrEmpty(token) || !tokens.TryRemove(token, out var datos)) return null;
        return datos.Expira >= DateTime.UtcNow ? datos.UsuarioId : null;
    }

    private void Limpiar()
    {
        var ahora = DateTime.UtcNow;
        foreach (var par in tokens.Where(t => t.Value.Expira < ahora).ToList())
            tokens.TryRemove(par.Key, out _);
    }
}
