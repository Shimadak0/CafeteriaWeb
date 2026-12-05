using CafeteriaWeb.Services;

namespace CafeteriaWeb.Tests.Unitarias;

/// <summary>Restricción del ERS: la entrega se valida con el folio único.</summary>
public class FolioTests
{
    [Theory]
    [InlineData("CAF-0427", "CAF-0427")]
    [InlineData("caf-0427", "CAF-0427")]
    [InlineData("CAF427", "CAF-0427")]
    [InlineData("427", "CAF-0427")]
    [InlineData("  caf - 12 ", "CAF-0012")]
    public void FolioEscritoDeDistintasFormas_SeNormaliza(string escrito, string esperado)
    {
        Assert.Equal(esperado, PedidoService.NormalizarFolio(escrito));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ABC")]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("CAF-'; DROP TABLE \"Pedidos\"; --")]
    public void FolioInvalido_DevuelveNulo(string? escrito)
    {
        Assert.Null(PedidoService.NormalizarFolio(escrito));
    }
}
