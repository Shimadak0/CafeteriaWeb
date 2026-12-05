using System.Text.Json;
using CafeteriaWeb.Models;
using CafeteriaWeb.Services;

namespace CafeteriaWeb.Tests.Unitarias;

/// <summary>RF-05, RF-06 y RF-08: carrito de compras.</summary>
public class CarritoServiceTests
{
    private static Producto Producto(int id, decimal precio, int existencias, bool visible = true) =>
        new() { Id = id, Nombre = $"Producto {id}", Precio = precio, CantidadDisponible = existencias, Visible = visible };

    [Fact]
    public void AgregarProductos_SumaCantidadesYTotal()
    {
        var carrito = new CarritoService();
        var torta = Producto(1, 50m, 20);
        var cafe = Producto(2, 20m, 20);

        carrito.Agregar(torta);
        carrito.Agregar(torta);
        carrito.Agregar(cafe);

        Assert.Equal(2, carrito.Elementos.Count);
        Assert.Equal(3, carrito.TotalPiezas);
        Assert.Equal(120m, carrito.Total);
    }

    [Fact]
    public void ProductoAgotadoOOculto_NoSeAgrega()
    {
        var carrito = new CarritoService();
        Assert.False(carrito.Agregar(Producto(1, 10m, 0)));
        Assert.False(carrito.Agregar(Producto(2, 10m, 5, visible: false)));
        Assert.True(carrito.EstaVacio);
    }

    [Fact]
    public void NoSePuedeAgregarMasDeLoQueHayEnExistencia()
    {
        var carrito = new CarritoService();
        var fruta = Producto(1, 25m, 2);

        Assert.True(carrito.Agregar(fruta));
        Assert.True(carrito.Agregar(fruta));
        Assert.False(carrito.Agregar(fruta));
        Assert.Equal(2, carrito.CantidadDe(1));
    }

    [Fact]
    public void ElMaximoPorProductoEsDiez()
    {
        var carrito = new CarritoService();
        var agua = Producto(1, 18m, 100);
        for (var i = 0; i < 15; i++) carrito.Agregar(agua);
        Assert.Equal(CarritoService.MaximoPorProducto, carrito.CantidadDe(1));
    }

    [Fact]
    public void ModificarCantidadYQuitar_RF08()
    {
        var carrito = new CarritoService();
        carrito.Agregar(Producto(1, 50m, 20));
        carrito.Agregar(Producto(2, 20m, 20));

        carrito.CambiarCantidad(1, 4);
        Assert.Equal(220m, carrito.Total);

        carrito.Quitar(2);
        Assert.Single(carrito.Elementos);
        Assert.Equal(200m, carrito.Total);

        carrito.CambiarCantidad(1, 0);
        Assert.True(carrito.EstaVacio);
    }

    [Fact]
    public void CambiarCantidad_NoPasaDeLasExistencias()
    {
        var carrito = new CarritoService();
        carrito.Agregar(Producto(1, 10m, 3));
        carrito.CambiarCantidad(1, 9);
        Assert.Equal(3, carrito.CantidadDe(1));
    }

    [Fact]
    public void CadaCambio_AvisaALaPantalla()
    {
        var carrito = new CarritoService();
        var avisos = 0;
        carrito.Cambio += () => avisos++;
        carrito.Agregar(Producto(1, 10m, 5));
        carrito.CambiarCantidad(1, 2);
        carrito.Vaciar();
        Assert.Equal(3, avisos);
    }

    [Fact]
    public void Serializar_GuardaSoloIdsYCantidades()
    {
        var carrito = new CarritoService();
        carrito.Agregar(Producto(7, 55m, 10));
        carrito.Agregar(Producto(7, 55m, 10));
        carrito.Notas = "Sin cebolla";

        var json = carrito.Serializar();
        Assert.NotNull(json);
        var guardado = JsonSerializer.Deserialize<CarritoGuardado>(json!)!;
        Assert.Equal(7, guardado.Lineas.Single().ProductoId);
        Assert.Equal(2, guardado.Lineas.Single().Cantidad);
        Assert.Equal("Sin cebolla", guardado.Notas);
        Assert.DoesNotContain("Precio", json); // el precio no viaja: se vuelve a leer de la base
    }

    [Fact]
    public void CarritoVacio_NoSeGuarda()
    {
        Assert.Null(new CarritoService().Serializar());
    }
}
