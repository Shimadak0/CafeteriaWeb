using CafeteriaWeb.Services;

namespace CafeteriaWeb.Tests.Integracion;

/// <summary>RF-04, RF-12, RF-13 y RF-14: gestión y consulta del menú.</summary>
public class MenuIntegracionTests : IDisposable
{
    private readonly BaseDePrueba b = new();
    public void Dispose() => b.Dispose();

    [Fact]
    public async Task CrearYModificarProducto()
    {
        var producto = await b.CrearProductoAsync("Chilaquiles", 55m, 40);
        Assert.True(producto.Id > 0);

        var copia = producto.Copiar();
        copia.Precio = 60m;
        copia.CantidadDisponible = 35;
        await b.Productos.ActualizarAsync(copia);

        var leido = await b.Productos.ObtenerPorIdAsync(producto.Id);
        Assert.Equal(60m, leido!.Precio);
        Assert.Equal(35, leido.CantidadDisponible);
        Assert.NotNull(leido.ActualizadoEn);
    }

    [Fact]
    public async Task NombreRepetido_SinImportarMayusculas_SeRechaza()
    {
        await b.CrearProductoAsync("Cafe americano", 20m, 10);
        await Assert.ThrowsAsync<InvalidOperationException>(() => b.CrearProductoAsync("CAFE AMERICANO", 22m, 5));
    }

    [Fact]
    public async Task ProductoEliminado_DesapareceDelMenuPeroNoDeLaBase()
    {
        var p = await b.CrearProductoAsync("Molletes", 40m, 10);
        await b.Productos.EliminarAsync(p.Id);

        Assert.Null(await b.Productos.ObtenerPorIdAsync(p.Id));
        Assert.DoesNotContain(await b.Productos.ObtenerTodosAsync(), x => x.Id == p.Id);
        Assert.Equal(10, await b.ExistenciasAsync(p.Id)); // el registro sigue para historial y reportes
    }

    [Fact]
    public async Task ProductoOculto_NoSeVeEnElMenuDelAlumno()
    {
        var p = await b.CrearProductoAsync("Enchiladas", 60m, 10);
        var copia = p.Copiar();
        copia.Visible = false;
        await b.Productos.ActualizarAsync(copia);

        Assert.DoesNotContain(await b.Productos.ObtenerTodosAsync(incluirOcultos: false), x => x.Id == p.Id);
        Assert.Contains(await b.Productos.ObtenerTodosAsync(incluirOcultos: true), x => x.Id == p.Id);
    }

    [Fact]
    public async Task TextoConSql_SeGuardaComoTextoNormal()
    {
        const string nombre = "Torta'); DROP TABLE \"Productos\"; --";
        var p = await b.CrearProductoAsync(nombre, 50m, 5);
        Assert.Equal(nombre, (await b.Productos.ObtenerPorIdAsync(p.Id))!.Nombre);
        Assert.Single(await b.Productos.ObtenerTodosAsync()); // la tabla sigue ahí
    }

    [Fact]
    public async Task CambiosAlMenu_QuedanEnLaBitacoraConElUsuario()
    {
        var personal = await b.CrearPersonalAsync();
        await b.IniciarSesionAsync(personal);
        var p = await b.CrearProductoAsync("Papas", 25m, 40);
        await b.Productos.EliminarAsync(p.Id);

        var eventos = await b.Bitacora.ObtenerRecientesAsync();
        Assert.Contains(eventos, e => e.Tipo == TipoEvento.ProductoCreado && e.NumeroControl == "CAF001");
        Assert.Contains(eventos, e => e.Tipo == TipoEvento.ProductoEliminado && e.Detalle == "Papas");
    }
}
