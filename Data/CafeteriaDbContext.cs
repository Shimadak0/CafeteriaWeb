using CafeteriaWeb.Models;
using Microsoft.EntityFrameworkCore;

namespace CafeteriaWeb.Data;

public class CafeteriaDbContext(DbContextOptions<CafeteriaDbContext> options) : DbContext(options)
{
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Pedido> Pedidos => Set<Pedido>();
    public DbSet<DetallePedido> DetallesPedido => Set<DetallePedido>();
    public DbSet<Notificacion> Notificaciones => Set<Notificacion>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Producto>(p =>
        {
            p.Property(x => x.Categoria).HasConversion<string>().HasMaxLength(20);
            // Los productos eliminados no aparecen en ninguna consulta normal.
            p.HasQueryFilter(x => !x.Eliminado);
            p.Ignore(x => x.Agotado);
        });

        modelBuilder.Entity<Usuario>(u =>
        {
            u.HasIndex(x => x.NumeroControl).IsUnique();
            u.Property(x => x.Rol).HasConversion<string>().HasMaxLength(30);
            u.Ignore(x => x.EsPersonal);
        });

        modelBuilder.Entity<Pedido>(p =>
        {
            p.HasIndex(x => x.Folio).IsUnique();
            p.HasIndex(x => new { x.Estado, x.CreadoEn });
            p.Property(x => x.Estado).HasConversion<string>().HasMaxLength(20);
            p.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
            p.HasMany(x => x.Detalles).WithOne(d => d.Pedido).HasForeignKey(d => d.PedidoId).OnDelete(DeleteBehavior.Cascade);
            p.Ignore(x => x.EstaActivo);
        });

        modelBuilder.Entity<DetallePedido>(d =>
        {
            d.Ignore(x => x.Subtotal);
            d.HasIndex(x => x.ProductoId);
        });

        modelBuilder.Entity<Notificacion>(n =>
        {
            n.HasIndex(x => new { x.UsuarioId, x.Leida });
        });
    }
}
