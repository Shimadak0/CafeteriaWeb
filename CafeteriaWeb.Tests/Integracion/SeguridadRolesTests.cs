using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;

namespace CafeteriaWeb.Tests.Integracion;

/// <summary>RNF de seguridad: control de acceso por roles en cada pantalla.</summary>
public class SeguridadRolesTests
{
    private static readonly Assembly App = typeof(CafeteriaWeb.Services.PedidoService).Assembly;

    private static IEnumerable<Type> Paginas(string carpeta) => App.GetTypes()
        .Where(t => t.Namespace == $"CafeteriaWeb.Components.Pages.{carpeta}" && t.GetCustomAttributes<RouteAttribute>().Any());

    [Fact]
    public void TodasLasPaginasDelPanel_SoloParaPersonal()
    {
        var paginas = Paginas("Admin").ToList();
        Assert.True(paginas.Count >= 5, "Se esperaban al menos 5 pantallas del panel");
        foreach (var pagina in paginas)
        {
            var autorizacion = pagina.GetCustomAttribute<AuthorizeAttribute>();
            Assert.True(autorizacion is not null, $"{pagina.Name} no exige inicio de sesión");
            Assert.False(string.IsNullOrEmpty(autorizacion!.Roles), $"{pagina.Name} no limita roles");
            Assert.DoesNotContain("Alumno", autorizacion.Roles);
            Assert.DoesNotContain("Profesor", autorizacion.Roles);
        }
    }

    [Fact]
    public void LaBitacora_SoloParaElAdministradorDelSistema()
    {
        var bitacora = Paginas("Admin").Single(t => t.Name == "Bitacora");
        Assert.Equal("AdministradorSistema", bitacora.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
    }

    [Fact]
    public void LasPaginasDelCliente_ExigenSesion()
    {
        var paginas = Paginas("Cliente").ToList();
        Assert.True(paginas.Count >= 4);
        Assert.All(paginas, p => Assert.NotNull(p.GetCustomAttribute<AuthorizeAttribute>()));
    }

    [Fact]
    public void LoginRegistroYPrivacidad_SonPublicas()
    {
        Assert.All(Paginas("Cuenta"), p => Assert.Null(p.GetCustomAttribute<AuthorizeAttribute>()));
        var privacidad = App.GetType("CafeteriaWeb.Components.Pages.Privacidad")!;
        Assert.Null(privacidad.GetCustomAttribute<AuthorizeAttribute>());
    }
}
