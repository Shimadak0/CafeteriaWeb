using CafeteriaWeb.Models;
using Microsoft.EntityFrameworkCore;

namespace CafeteriaWeb.Data;

public class CafeteriaDbContext(DbContextOptions<CafeteriaDbContext> options) : DbContext(options)
{
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();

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
    }
}
