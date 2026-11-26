using CafeteriaWeb.Models;

namespace CafeteriaWeb.Services;

/// <summary>
/// Usuario que tiene la sesión abierta en este circuito de Blazor.
///
/// Es una versión mínima para poder construir y probar las pantallas del
/// Sprint 4. El inicio de sesión del Sprint 3 debe llamar a IniciarSesion();
/// para la entrega conviene cambiarlo por autenticación con cookies
/// (AuthenticationStateProvider) y aplicar la expiración de 20 minutos.
/// </summary>
public class SesionService
{
    public Usuario? UsuarioActual { get; private set; }

    public bool EstaAutenticado => UsuarioActual is not null;

    public bool EsPersonal => UsuarioActual?.EsPersonal == true;

    public event Action? Cambio;

    public void IniciarSesion(Usuario usuario)
    {
        UsuarioActual = usuario;
        Cambio?.Invoke();
    }

    public void Actualizar(Usuario usuario)
    {
        if (UsuarioActual?.Id == usuario.Id)
        {
            UsuarioActual = usuario;
            Cambio?.Invoke();
        }
    }

    public void CerrarSesion()
    {
        UsuarioActual = null;
        Cambio?.Invoke();
    }
}
