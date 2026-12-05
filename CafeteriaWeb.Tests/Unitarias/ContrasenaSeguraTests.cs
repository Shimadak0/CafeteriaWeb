using CafeteriaWeb.Validation;

namespace CafeteriaWeb.Tests.Unitarias;

/// <summary>RF-02: la contraseña debe llevar minúscula, mayúscula, número, símbolo y 8 caracteres.</summary>
public class ContrasenaSeguraTests
{
    [Theory]
    [InlineData("Cafe#2026")]
    [InlineData("Tec.Morelia9")]
    [InlineData("aB3$aB3$")]
    public void ContrasenaQueCumpleTodasLasReglas_NoTieneFaltantes(string contrasena)
    {
        Assert.Empty(ContrasenaSeguraAttribute.ReglasFaltantes(contrasena));
    }

    [Theory]
    [InlineData("Ca#1", "al menos 8 caracteres")]
    [InlineData("CAFE#2026", "una minúscula")]
    [InlineData("cafe#2026", "una mayúscula")]
    [InlineData("Cafe#Itm!", "un número")]
    [InlineData("Cafe2026x", "un símbolo")]
    public void ContrasenaDebil_ReportaLaReglaQueFalta(string contrasena, string reglaEsperada)
    {
        Assert.Contains(reglaEsperada, ContrasenaSeguraAttribute.ReglasFaltantes(contrasena));
    }

    [Fact]
    public void ContrasenaVacia_FaltanLasCincoReglas()
    {
        Assert.Equal(5, ContrasenaSeguraAttribute.ReglasFaltantes(string.Empty).Count);
    }
}
