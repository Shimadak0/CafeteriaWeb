using CafeteriaWeb.Models;
using CafeteriaWeb.Services;

namespace CafeteriaWeb.Tests.Unitarias;

public class TokensInicioSesionTests
{
    [Fact]
    public void ElToken_SoloSePuedeUsarUnaVez()
    {
        var tokens = new TokensInicioSesion();
        var token = tokens.Crear(42);

        Assert.Equal(42, tokens.Consumir(token));
        Assert.Null(tokens.Consumir(token));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("token-inventado")]
    public void TokenInexistente_NoDaAcceso(string? token)
    {
        Assert.Null(new TokensInicioSesion().Consumir(token));
    }

    [Fact]
    public void CadaToken_EsAleatorioYLargo()
    {
        var tokens = new TokensInicioSesion();
        var a = tokens.Crear(1);
        var b = tokens.Crear(1);
        Assert.NotEqual(a, b);
        Assert.Equal(64, a.Length); // 32 bytes aleatorios en hexadecimal
    }
}

public class ModelosTests
{
    [Theory]
    [InlineData(EstadoPedido.Pendiente, true)]
    [InlineData(EstadoPedido.EnPreparacion, true)]
    [InlineData(EstadoPedido.Listo, true)]
    [InlineData(EstadoPedido.Entregado, false)]
    [InlineData(EstadoPedido.Cancelado, false)]
    public void PedidoActivo_SegunSuEstado(EstadoPedido estado, bool activo)
    {
        Assert.Equal(activo, new Pedido { Estado = estado }.EstaActivo);
    }

    [Fact]
    public void ProductoSinExistencias_EstaAgotado()
    {
        Assert.True(new Producto { CantidadDisponible = 0 }.Agotado);
        Assert.False(new Producto { CantidadDisponible = 1 }.Agotado);
    }

    [Theory]
    [InlineData(RolUsuario.PersonalCafeteria, true)]
    [InlineData(RolUsuario.AdministradorSistema, true)]
    [InlineData(RolUsuario.Alumno, false)]
    [InlineData(RolUsuario.Profesor, false)]
    [InlineData(RolUsuario.Administrativo, false)]
    public void SoloElPersonal_EsPersonal(RolUsuario rol, bool esPersonal)
    {
        Assert.Equal(esPersonal, new Usuario { Rol = rol }.EsPersonal);
    }

    [Fact]
    public void ZonaHoraria_ElDiaEnMoreliaEmpiezaALasSeisUtc()
    {
        var inicio = ZonaHoraria.InicioDelDiaUtc(new DateOnly(2026, 12, 4));
        Assert.Equal(new DateTime(2026, 12, 4, 6, 0, 0), inicio);
    }
}
