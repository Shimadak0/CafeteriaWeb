using System.Globalization;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace CafeteriaWeb.Services;

/// <summary>Genera el PDF del reporte de ventas (RF-15) con QuestPDF.</summary>
public static class ReportePdf
{
    private static readonly CultureInfo Mx = new("es-MX");
    private const string Azul = "#1B396A";

    /// <param name="accesos">Estadísticas de acceso del mismo periodo (se omiten si es null).</param>
    /// <param name="titulo">Por ejemplo "Reporte semanal automático".</param>
    public static byte[] Generar(ReporteVentas r, EstadisticasAcceso? accesos = null, string titulo = "Reporte de ventas")
    {
        return Document.Create(documento =>
        {
            documento.Page(pagina =>
            {
                pagina.Size(PageSizes.Letter);
                pagina.Margin(40);
                pagina.DefaultTextStyle(t => t.FontSize(11));

                pagina.Header().Column(col =>
                {
                    col.Item().Text($"Cafetería ITM · {titulo}").FontSize(18).Bold().FontColor(Azul);
                    col.Item().Text($"Periodo: {r.Desde.ToString("dd/MM/yyyy", Mx)} al {r.Hasta.ToString("dd/MM/yyyy", Mx)}")
                        .FontColor(Colors.Grey.Darken1);
                });

                pagina.Content().PaddingVertical(16).Column(col =>
                {
                    col.Spacing(16);

                    col.Item().Row(fila =>
                    {
                        fila.Spacing(8);
                        Indicador(fila, "Ventas totales", r.VentasTotales.ToString("C", Mx));
                        Indicador(fila, "Pedidos entregados", r.PedidosEntregados.ToString(Mx));
                        Indicador(fila, "Ticket promedio", r.TicketPromedio.ToString("C", Mx));
                        Indicador(fila, "Pedidos cancelados", r.PedidosCancelados.ToString(Mx));
                    });

                    col.Item().Text("Ventas por día").FontSize(13).Bold().FontColor(Azul);
                    col.Item().Table(tabla =>
                    {
                        tabla.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn(2);
                            c.RelativeColumn();
                            c.RelativeColumn();
                        });
                        tabla.Header(h =>
                        {
                            Encabezado(h.Cell(), "Día");
                            Encabezado(h.Cell().AlignRight(), "Pedidos");
                            Encabezado(h.Cell().AlignRight(), "Ventas");
                        });
                        foreach (var dia in r.PorDia)
                        {
                            Celda(tabla.Cell(), dia.Dia.ToString("ddd dd/MM/yyyy", Mx));
                            Celda(tabla.Cell().AlignRight(), dia.Pedidos.ToString(Mx));
                            Celda(tabla.Cell().AlignRight(), dia.Total.ToString("C", Mx));
                        }
                    });

                    col.Item().Text("Productos más vendidos").FontSize(13).Bold().FontColor(Azul);
                    if (r.MasVendidos.Count == 0)
                    {
                        col.Item().Text("No hubo ventas en este periodo.").FontColor(Colors.Grey.Darken1);
                    }
                    else
                    {
                        col.Item().Table(tabla =>
                        {
                            tabla.ColumnsDefinition(c =>
                            {
                                c.RelativeColumn(2);
                                c.RelativeColumn();
                                c.RelativeColumn();
                            });
                            tabla.Header(h =>
                            {
                                Encabezado(h.Cell(), "Producto");
                                Encabezado(h.Cell().AlignRight(), "Unidades");
                                Encabezado(h.Cell().AlignRight(), "Importe");
                            });
                            foreach (var p in r.MasVendidos)
                            {
                                Celda(tabla.Cell(), p.Nombre);
                                Celda(tabla.Cell().AlignRight(), p.Unidades.ToString(Mx));
                                Celda(tabla.Cell().AlignRight(), p.Importe.ToString("C", Mx));
                            }
                        });
                    }

                    if (accesos is not null)
                    {
                        col.Item().Text("Estadísticas de acceso").FontSize(13).Bold().FontColor(Azul);
                        col.Item().Row(fila =>
                        {
                            fila.Spacing(8);
                            Indicador(fila, "Inicios de sesión", accesos.InicioSesion.ToString(Mx));
                            Indicador(fila, "Usuarios distintos", accesos.UsuariosDistintos.ToString(Mx));
                            Indicador(fila, "Intentos fallidos", accesos.IntentosFallidos.ToString(Mx));
                            Indicador(fila, "Cuentas nuevas", accesos.Registros.ToString(Mx));
                        });
                    }
                });

                pagina.Footer().AlignCenter().Text(t =>
                {
                    t.Span("Generado el ").FontSize(9).FontColor(Colors.Grey.Darken1);
                    t.Span(ZonaHoraria.Formatear(DateTime.UtcNow)).FontSize(9).FontColor(Colors.Grey.Darken1);
                });
            });
        }).GeneratePdf();
    }

    private static void Indicador(RowDescriptor fila, string titulo, string valor)
    {
        fila.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2).Padding(8).Column(c =>
        {
            c.Item().Text(titulo).FontSize(9).FontColor(Colors.Grey.Darken1);
            c.Item().Text(valor).FontSize(15).Bold();
        });
    }

    private static void Encabezado(IContainer celda, string texto) =>
        celda.BorderBottom(1).BorderColor(Colors.Grey.Lighten1).PaddingVertical(4).Text(texto).Bold();

    private static void Celda(IContainer celda, string texto) =>
        celda.BorderBottom(1).BorderColor(Colors.Grey.Lighten3).PaddingVertical(3).Text(texto);
}
