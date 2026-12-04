using System.Security.Claims;
using CafeteriaWeb.Models;

namespace CafeteriaWeb.Services;

/// <summary>
/// Usuario que tiene la sesión abierta en este circuito de Blazor.
/// La sesión real vive en la cookie de autenticación (ver Program.cs); al abrir
/// la aplicación, MainLayout lee la cookie y llama a CargarAsync.
/// </summary>
public class SesionService(UsuarioService usuarios)
{
    public Usuario? UsuarioActual { get; private set; }

    public bool EstaAutenticado => UsuarioActual is not null;

    public bool EsPersonal => UsuarioActual?.EsPersonal == true;

    public event Action? Cambio;

    /// <summary>Carga el usuario indicado por la cookie, si aún no está cargado.</summary>
    public async Task CargarAsync(ClaimsPrincipal principal)
    {
        if (UsuarioActual is not null) return;
        var id = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (int.TryParse(id, out var usuarioId))
        {
            UsuarioActual = await usuarios.ObtenerPorIdAsync(usuarioId);
            Cambio?.Invoke();
        }
    }

    public void Actualizar(Usuario usuario)
    {
        if (UsuarioActual?.Id == usuario.Id)
        {
            UsuarioActual = usuario;
            Cambio?.Invoke();
        }
    }

    public void Limpiar()
    {
        UsuarioActual = null;
        Cambio?.Invoke();
    }
}
