using CafeteriaWeb.Data;
using CafeteriaWeb.Models;
using CafeteriaWeb.Validation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CafeteriaWeb.Services;

/// <summary>
/// Operaciones sobre usuarios. RF-03 Consultar perfil (nombre, foto y contraseña).
/// CrearAsync y VerificarCredencialesAsync quedan listos para el registro e
/// inicio de sesión del Sprint 3.
/// </summary>
public class UsuarioService(IDbContextFactory<CafeteriaDbContext> fabrica)
{
    // Hash con PBKDF2 + sal aleatoria (requisito de seguridad: cifrado de credenciales).
    private readonly PasswordHasher<Usuario> hasher = new();

    public async Task<Usuario?> ObtenerPorIdAsync(int id)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        return await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
    }

    public async Task<Usuario> CrearAsync(Usuario datos, string contrasena)
    {
        var faltantes = ContrasenaSeguraAttribute.ReglasFaltantes(contrasena);
        if (faltantes.Count > 0)
            throw new InvalidOperationException("La contraseña debe incluir " + string.Join(", ", faltantes) + ".");

        await using var db = await fabrica.CreateDbContextAsync();
        var numero = datos.NumeroControl.Trim();
        if (await db.Usuarios.AnyAsync(u => u.NumeroControl == numero))
            throw new InvalidOperationException("Ese número de control ya está registrado.");

        var usuario = new Usuario
        {
            NumeroControl = numero,
            Nombre = datos.Nombre.Trim(),
            Rol = datos.Rol,
            FotoUrl = datos.FotoUrl,
            RecibirNotificaciones = datos.RecibirNotificaciones,
        };
        usuario.ContrasenaHash = hasher.HashPassword(usuario, contrasena);

        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();
        return usuario;
    }

    /// <summary>Para el inicio de sesión (RF-01, Sprint 3).</summary>
    public async Task<Usuario?> VerificarCredencialesAsync(string numeroControl, string contrasena)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        var usuario = await db.Usuarios.AsNoTracking()
            .FirstOrDefaultAsync(u => u.NumeroControl == numeroControl.Trim());
        if (usuario is null) return null;

        var resultado = hasher.VerifyHashedPassword(usuario, usuario.ContrasenaHash, contrasena);
        return resultado == PasswordVerificationResult.Failed ? null : usuario;
    }

    /// <summary>RF-03: el usuario edita su nombre, su foto y sus avisos.</summary>
    public async Task<Usuario> ActualizarPerfilAsync(int id, string nombre, string? fotoUrl, bool recibirNotificaciones)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == id)
            ?? throw new InvalidOperationException("El usuario no existe.");

        usuario.Nombre = nombre.Trim();
        usuario.FotoUrl = fotoUrl;
        usuario.RecibirNotificaciones = recibirNotificaciones;
        await db.SaveChangesAsync();
        return usuario;
    }

    /// <summary>RF-03: cambio de contraseña verificando la actual.</summary>
    public async Task CambiarContrasenaAsync(int id, string actual, string nueva)
    {
        await using var db = await fabrica.CreateDbContextAsync();
        var usuario = await db.Usuarios.FirstOrDefaultAsync(u => u.Id == id)
            ?? throw new InvalidOperationException("El usuario no existe.");

        if (hasher.VerifyHashedPassword(usuario, usuario.ContrasenaHash, actual) == PasswordVerificationResult.Failed)
            throw new InvalidOperationException("La contraseña actual no es correcta.");

        var faltantes = ContrasenaSeguraAttribute.ReglasFaltantes(nueva);
        if (faltantes.Count > 0)
            throw new InvalidOperationException("La nueva contraseña debe incluir " + string.Join(", ", faltantes) + ".");

        usuario.ContrasenaHash = hasher.HashPassword(usuario, nueva);
        await db.SaveChangesAsync();
    }
}
