using CafeteriaWeb.Models;

namespace CafeteriaWeb.Tests.Integracion;

/// <summary>RF-01, RF-02, RF-03 contra una base de datos real (SQLite en memoria).</summary>
public class UsuariosIntegracionTests : IDisposable
{
    private readonly BaseDePrueba b = new();
    public void Dispose() => b.Dispose();

    [Fact]
    public async Task Registro_GuardaLaContrasenaCifrada()
    {
        var alumno = await b.CrearAlumnoAsync();
        var guardado = await b.Usuarios.ObtenerPorIdAsync(alumno.Id);

        Assert.NotNull(guardado);
        Assert.NotEqual(BaseDePrueba.Contrasena, guardado!.ContrasenaHash);
        Assert.DoesNotContain(BaseDePrueba.Contrasena, guardado.ContrasenaHash);
        Assert.True(guardado.ContrasenaHash.Length > 40);
    }

    [Fact]
    public async Task DosUsuariosConLaMismaContrasena_TienenHashDistinto()
    {
        var a = await b.CrearAlumnoAsync("24120001");
        var c = await b.CrearAlumnoAsync("24120002");
        Assert.NotEqual(a.ContrasenaHash, c.ContrasenaHash); // sal aleatoria
    }

    [Fact]
    public async Task NumeroDeControlRepetido_SeRechaza()
    {
        await b.CrearAlumnoAsync("24120001");
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => b.CrearAlumnoAsync("24120001"));
        Assert.Contains("ya está registrado", error.Message);
    }

    [Fact]
    public async Task ContrasenaDebil_NoPermiteRegistrarse()
    {
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            b.Usuarios.CrearAsync(new Usuario { NumeroControl = "24120009", Nombre = "X" }, "12345678"));
    }

    [Fact]
    public async Task InicioDeSesion_ConCredencialesCorrectasEIncorrectas()
    {
        await b.CrearAlumnoAsync("24120001");

        Assert.NotNull(await b.Usuarios.VerificarCredencialesAsync("24120001", BaseDePrueba.Contrasena));
        Assert.NotNull(await b.Usuarios.VerificarCredencialesAsync(" 24120001 ", BaseDePrueba.Contrasena));
        Assert.Null(await b.Usuarios.VerificarCredencialesAsync("24120001", "Otra#2026"));
        Assert.Null(await b.Usuarios.VerificarCredencialesAsync("99999999", BaseDePrueba.Contrasena));
    }

    [Theory]
    [InlineData("' OR '1'='1")]
    [InlineData("24120001' --")]
    [InlineData("\" OR \"\"=\"")]
    public async Task InyeccionSqlEnElLogin_NoDaAcceso(string ataque)
    {
        await b.CrearAlumnoAsync("24120001");
        Assert.Null(await b.Usuarios.VerificarCredencialesAsync(ataque, ataque));
        Assert.Null(await b.Usuarios.VerificarCredencialesAsync("24120001", "' OR '1'='1"));
    }

    [Fact]
    public async Task Perfil_SeActualizaYCambiaLaContrasena()
    {
        var alumno = await b.CrearAlumnoAsync();

        var actualizado = await b.Usuarios.ActualizarPerfilAsync(alumno.Id, "  Annet Martínez  ", null, false);
        Assert.Equal("Annet Martínez", actualizado.Nombre);
        Assert.False(actualizado.RecibirNotificaciones);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            b.Usuarios.CambiarContrasenaAsync(alumno.Id, "Incorrecta#1", "Nueva#2027"));

        await b.Usuarios.CambiarContrasenaAsync(alumno.Id, BaseDePrueba.Contrasena, "Nueva#2027");
        Assert.Null(await b.Usuarios.VerificarCredencialesAsync(alumno.NumeroControl, BaseDePrueba.Contrasena));
        Assert.NotNull(await b.Usuarios.VerificarCredencialesAsync(alumno.NumeroControl, "Nueva#2027"));
    }
}
