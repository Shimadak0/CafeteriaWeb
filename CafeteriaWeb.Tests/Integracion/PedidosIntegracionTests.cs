using CafeteriaWeb.Models;
using CafeteriaWeb.Services;

namespace CafeteriaWeb.Tests.Integracion;

/// <summary>RF-07, RF-09, RF-10, RF-11, RF-15 y RF-16: ciclo completo de un pedido.</summary>
public class PedidosIntegracionTests : IDisposable
{
    private readonly BaseDePrueba b = new();
    public void Dispose() => b.Dispose();

    [Fact]
    public async Task RealizarPedido_ReservaExistenciasYGeneraFolio()
    {
        var alumno = await b.CrearAlumnoAsync();
        var torta = await b.CrearProductoAsync("Torta", 50m, 10);
        var agua = await b.CrearProductoAsync("Agua", 18m, 20, cocina: false);

        var pedido = await b.Pedidos.CrearAsync(alumno.Id,
            new[] { new ProductoSolicitado(torta.Id, 2), new ProductoSolicitado(agua.Id, 1) }, "Sin cebolla");

        Assert.Matches(@"^CAF-\d{4}$", pedido.Folio);
        Assert.Equal(118m, pedido.Total);
        Assert.Equal(EstadoPedido.Pendiente, pedido.Estado);
        Assert.True(pedido.RequiereCocina); // la torta genera comanda
        Assert.Equal(8, await b.ExistenciasAsync(torta.Id));
        Assert.Equal(19, await b.ExistenciasAsync(agua.Id));
    }

    [Fact]
    public async Task FoliosDeVariosPedidos_SonUnicos()
    {
        var alumno = await b.CrearAlumnoAsync();
        var cafe = await b.CrearProductoAsync("Café", 20m, 50, cocina: false);
        var folios = new HashSet<string>();
        for (var i = 0; i < 5; i++)
            folios.Add((await b.Pedidos.CrearAsync(alumno.Id, new[] { new ProductoSolicitado(cafe.Id, 1) }, null)).Folio);
        Assert.Equal(5, folios.Count);
    }

    [Fact]
    public async Task SinExistenciasSuficientes_NoSeGuardaNada()
    {
        var alumno = await b.CrearAlumnoAsync();
        var torta = await b.CrearProductoAsync("Torta", 50m, 10);
        var fruta = await b.CrearProductoAsync("Fruta", 25m, 1);

        await Assert.ThrowsAsync<InvalidOperationException>(() => b.Pedidos.CrearAsync(alumno.Id,
            new[] { new ProductoSolicitado(torta.Id, 3), new ProductoSolicitado(fruta.Id, 2) }, null));

        Assert.Equal(10, await b.ExistenciasAsync(torta.Id)); // la transacción deshizo la reserva de la torta
        Assert.Equal(1, await b.ExistenciasAsync(fruta.Id));
        Assert.Empty(await b.Pedidos.ObtenerDeUsuarioAsync(alumno.Id));
    }

    [Fact]
    public async Task UltimaPieza_SoloLaObtieneUnPedido()
    {
        var a1 = await b.CrearAlumnoAsync("24120001");
        var a2 = await b.CrearAlumnoAsync("24120002");
        var fruta = await b.CrearProductoAsync("Fruta", 25m, 1);

        await b.Pedidos.CrearAsync(a1.Id, new[] { new ProductoSolicitado(fruta.Id, 1) }, null);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            b.Pedidos.CrearAsync(a2.Id, new[] { new ProductoSolicitado(fruta.Id, 1) }, null));
        Assert.Equal(0, await b.ExistenciasAsync(fruta.Id));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(11)]
    public async Task CantidadFueraDeRango_SeRechaza(int cantidad)
    {
        var alumno = await b.CrearAlumnoAsync();
        var torta = await b.CrearProductoAsync("Torta", 50m, 100);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            b.Pedidos.CrearAsync(alumno.Id, new[] { new ProductoSolicitado(torta.Id, cantidad) }, null));
    }

    [Fact]
    public async Task CarritoVacio_NoGeneraPedido()
    {
        var alumno = await b.CrearAlumnoAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            b.Pedidos.CrearAsync(alumno.Id, Array.Empty<ProductoSolicitado>(), null));
    }

    [Fact]
    public async Task CancelarPedidoPendiente_DevuelveExistencias()
    {
        var alumno = await b.CrearAlumnoAsync();
        var torta = await b.CrearProductoAsync("Torta", 50m, 10);
        var pedido = await b.Pedidos.CrearAsync(alumno.Id, new[] { new ProductoSolicitado(torta.Id, 4) }, null);

        await b.Pedidos.CancelarAsync(pedido.Id, alumno.Id);

        Assert.Equal(10, await b.ExistenciasAsync(torta.Id));
        Assert.Equal(EstadoPedido.Cancelado, (await b.Pedidos.ObtenerAsync(pedido.Id))!.Estado);
    }

    [Fact]
    public async Task NoSePuedeCancelarUnPedidoAjeno()
    {
        var duena = await b.CrearAlumnoAsync("24120001");
        var otro = await b.CrearAlumnoAsync("24120002");
        var torta = await b.CrearProductoAsync("Torta", 50m, 10);
        var pedido = await b.Pedidos.CrearAsync(duena.Id, new[] { new ProductoSolicitado(torta.Id, 1) }, null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => b.Pedidos.CancelarAsync(pedido.Id, otro.Id));
        Assert.Equal(EstadoPedido.Pendiente, (await b.Pedidos.ObtenerAsync(pedido.Id))!.Estado);
    }

    [Fact]
    public async Task PedidoEnPreparacion_YaNoSePuedeCancelar()
    {
        var alumno = await b.CrearAlumnoAsync();
        var torta = await b.CrearProductoAsync("Torta", 50m, 10);
        var pedido = await b.Pedidos.CrearAsync(alumno.Id, new[] { new ProductoSolicitado(torta.Id, 1) }, null);
        await b.Pedidos.AvanzarAsync(pedido.Id);

        await Assert.ThrowsAsync<InvalidOperationException>(() => b.Pedidos.CancelarAsync(pedido.Id, alumno.Id));
    }

    [Fact]
    public async Task CicloCompleto_PendienteAEntregado_ConNotificaciones()
    {
        var alumno = await b.CrearAlumnoAsync();
        var torta = await b.CrearProductoAsync("Torta", 50m, 10);
        var pedido = await b.Pedidos.CrearAsync(alumno.Id, new[] { new ProductoSolicitado(torta.Id, 1) }, null);

        var avisosEnVivo = 0;
        b.Eventos.NotificacionNueva += id => { if (id == alumno.Id) avisosEnVivo++; };

        // RF-16: aparece en pendientes de la cafetería
        Assert.Contains(await b.Pedidos.ObtenerActivosAsync(), p => p.Id == pedido.Id);

        await b.Pedidos.AvanzarAsync(pedido.Id); // En preparación
        await b.Pedidos.AvanzarAsync(pedido.Id); // Listo

        // RF-11: dos avisos guardados y enviados en vivo
        Assert.Equal(2, await b.Notificaciones.ContarNoLeidasAsync(alumno.Id));
        Assert.Equal(2, avisosEnVivo);
        Assert.Contains("listo", (await b.Notificaciones.ObtenerRecientesAsync(alumno.Id, 1)).Single().Titulo);

        // Restricción del ERS: se entrega validando el folio
        var entregado = await b.Pedidos.EntregarPorFolioAsync(pedido.Folio.ToLowerInvariant());
        Assert.Equal(EstadoPedido.Entregado, entregado.Estado);
        Assert.DoesNotContain(await b.Pedidos.ObtenerActivosAsync(), p => p.Id == pedido.Id);

        // RF-10: queda en el historial con lo pedido y lo pagado
        var historial = await b.Pedidos.ObtenerDeUsuarioAsync(alumno.Id);
        Assert.Equal(50m, historial.Single().Total);
        Assert.Equal("Torta", historial.Single().Detalles.Single().NombreProducto);

        await b.Notificaciones.MarcarTodasLeidasAsync(alumno.Id);
        Assert.Equal(0, await b.Notificaciones.ContarNoLeidasAsync(alumno.Id));
    }

    [Fact]
    public async Task UsuarioSinAvisos_NoRecibeNotificaciones()
    {
        var alumno = await b.CrearAlumnoAsync();
        await b.Usuarios.ActualizarPerfilAsync(alumno.Id, alumno.Nombre, null, recibirNotificaciones: false);
        var torta = await b.CrearProductoAsync("Torta", 50m, 10);
        var pedido = await b.Pedidos.CrearAsync(alumno.Id, new[] { new ProductoSolicitado(torta.Id, 1) }, null);

        await b.Pedidos.AvanzarAsync(pedido.Id);
        Assert.Equal(0, await b.Notificaciones.ContarNoLeidasAsync(alumno.Id));
    }

    [Fact]
    public async Task NoSeEntregaUnPedidoQueNoEstaListo()
    {
        var alumno = await b.CrearAlumnoAsync();
        var torta = await b.CrearProductoAsync("Torta", 50m, 10);
        var pedido = await b.Pedidos.CrearAsync(alumno.Id, new[] { new ProductoSolicitado(torta.Id, 1) }, null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => b.Pedidos.EntregarPorFolioAsync(pedido.Folio));
        await Assert.ThrowsAsync<InvalidOperationException>(() => b.Pedidos.EntregarPorFolioAsync("CAF-9999"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => b.Pedidos.EntregarPorFolioAsync("hola"));
    }

    [Fact]
    public async Task ReporteDeVentas_CuentaEntregadosYCancelados()
    {
        var alumno = await b.CrearAlumnoAsync();
        var torta = await b.CrearProductoAsync("Torta", 50m, 20);
        var cafe = await b.CrearProductoAsync("Café", 20m, 20, cocina: false);

        var p1 = await b.Pedidos.CrearAsync(alumno.Id, new[] { new ProductoSolicitado(torta.Id, 2), new ProductoSolicitado(cafe.Id, 1) }, null);
        var p2 = await b.Pedidos.CrearAsync(alumno.Id, new[] { new ProductoSolicitado(cafe.Id, 3) }, null);
        var p3 = await b.Pedidos.CrearAsync(alumno.Id, new[] { new ProductoSolicitado(torta.Id, 1) }, null);
        foreach (var p in new[] { p1, p2 })
        {
            await b.Pedidos.AvanzarAsync(p.Id);
            await b.Pedidos.AvanzarAsync(p.Id);
            await b.Pedidos.EntregarPorFolioAsync(p.Folio);
        }
        await b.Pedidos.CancelarAsync(p3.Id, alumno.Id);

        var hoy = ZonaHoraria.Hoy();
        var reporte = await b.Reportes.GenerarAsync(hoy.AddDays(-6), hoy);

        Assert.Equal(180m, reporte.VentasTotales); // 120 + 60
        Assert.Equal(2, reporte.PedidosEntregados);
        Assert.Equal(90m, reporte.TicketPromedio);
        Assert.Equal(1, reporte.PedidosCancelados);
        Assert.Equal(7, reporte.PorDia.Count);
        Assert.Equal("Café", reporte.MasVendidos.First().Nombre); // 4 piezas contra 2
        Assert.NotEmpty(ReportePdf.Generar(reporte, EstadisticasAcceso.Vacias)); // el PDF se genera
    }

    [Fact]
    public async Task ReporteDeMasDeUnAnio_SeRechaza()
    {
        var hoy = ZonaHoraria.Hoy();
        await Assert.ThrowsAsync<InvalidOperationException>(() => b.Reportes.GenerarAsync(hoy.AddDays(-400), hoy));
    }

    [Fact]
    public async Task CadaPasoDelPedido_QuedaEnLaBitacora()
    {
        var alumno = await b.CrearAlumnoAsync();
        await b.IniciarSesionAsync(alumno);
        var torta = await b.CrearProductoAsync("Torta", 50m, 10);
        var pedido = await b.Pedidos.CrearAsync(alumno.Id, new[] { new ProductoSolicitado(torta.Id, 1) }, null);
        await b.Pedidos.CancelarAsync(pedido.Id, alumno.Id);

        var eventos = await b.Bitacora.ObtenerRecientesAsync();
        Assert.Contains(eventos, e => e.Tipo == TipoEvento.PedidoCreado && e.UsuarioId == alumno.Id && e.Detalle!.StartsWith(pedido.Folio));
        Assert.Contains(eventos, e => e.Tipo == TipoEvento.PedidoCancelado && e.Detalle == pedido.Folio);
    }

    [Fact]
    public async Task CarritoGuardado_SeRestauraConPreciosDeLaBase()
    {
        var torta = await b.CrearProductoAsync("Torta", 50m, 10);
        var original = new CarritoService();
        original.Agregar(torta);
        original.Agregar(torta);
        var json = original.Serializar();

        // el precio cambia mientras el usuario estaba sin conexión
        var copia = torta.Copiar();
        copia.Precio = 55m;
        await b.Productos.ActualizarAsync(copia);

        var restaurado = new CarritoService();
        Assert.True(await restaurado.RestaurarAsync(json, b.Productos));
        Assert.Equal(2, restaurado.CantidadDe(torta.Id));
        Assert.Equal(110m, restaurado.Total);
    }

    [Fact]
    public async Task CarritoGuardado_IgnoraProductosEliminados()
    {
        var torta = await b.CrearProductoAsync("Torta", 50m, 10);
        var cafe = await b.CrearProductoAsync("Café", 20m, 10, cocina: false);
        var original = new CarritoService();
        original.Agregar(torta);
        original.Agregar(cafe);
        var json = original.Serializar();
        await b.Productos.EliminarAsync(torta.Id);

        var restaurado = new CarritoService();
        await restaurado.RestaurarAsync(json, b.Productos);
        Assert.Single(restaurado.Elementos);
        Assert.Equal(cafe.Id, restaurado.Elementos.Single().ProductoId);
    }
}
