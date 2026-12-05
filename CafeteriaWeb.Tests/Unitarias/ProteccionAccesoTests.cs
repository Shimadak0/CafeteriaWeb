using CafeteriaWeb.Services;

namespace CafeteriaWeb.Tests.Unitarias;

/// <summary>RNF de seguridad: bloqueo por intentos fallidos de inicio de sesión.</summary>
public class ProteccionAccesoTests
{
    [Fact]
    public void CuatroFallos_TodaviaPermiteIntentar()
    {
        var proteccion = new ProteccionAcceso();
        for (var i = 0; i < ProteccionAcceso.IntentosPermitidos - 1; i++)
            Assert.False(proteccion.RegistrarFallo("24120001"));
        Assert.Null(proteccion.MinutosBloqueado("24120001"));
    }

    [Fact]
    public void CincoFallos_BloqueanElNumeroDeControl()
    {
        var proteccion = new ProteccionAcceso();
        var bloqueada = false;
        for (var i = 0; i < ProteccionAcceso.IntentosPermitidos; i++)
            bloqueada = proteccion.RegistrarFallo("24120001");

        Assert.True(bloqueada);
        var minutos = proteccion.MinutosBloqueado("24120001");
        Assert.NotNull(minutos);
        Assert.InRange(minutos!.Value, 1, (int)ProteccionAcceso.Bloqueo.TotalMinutes);
    }

    [Fact]
    public void ElBloqueo_NoAfectaAOtrosUsuarios()
    {
        var proteccion = new ProteccionAcceso();
        for (var i = 0; i < ProteccionAcceso.IntentosPermitidos; i++) proteccion.RegistrarFallo("24120001");
        Assert.Null(proteccion.MinutosBloqueado("24120002"));
    }

    [Fact]
    public void UnInicioCorrecto_ReiniciaLosFallos()
    {
        var proteccion = new ProteccionAcceso();
        for (var i = 0; i < ProteccionAcceso.IntentosPermitidos - 1; i++) proteccion.RegistrarFallo("CAF001");
        proteccion.RegistrarExito("CAF001");
        Assert.False(proteccion.RegistrarFallo("CAF001"));
    }

    [Fact]
    public void ElNumeroDeControl_NoDistingueMayusculasNiEspacios()
    {
        var proteccion = new ProteccionAcceso();
        for (var i = 0; i < ProteccionAcceso.IntentosPermitidos; i++) proteccion.RegistrarFallo(" caf001 ");
        Assert.NotNull(proteccion.MinutosBloqueado("CAF001"));
    }
}
