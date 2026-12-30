using InventoryService.Models;
using Microsoft.EntityFrameworkCore;

namespace InventoryService.Data;

public class InventoryDbContext : DbContext
{
    public InventoryDbContext(DbContextOptions<InventoryDbContext> options)
        : base(options)
    {
    }

    public DbSet<ProductStock> ProductStocks => Set<ProductStock>();

    public DbSet<InventoryReservation> InventoryReservations => Set<InventoryReservation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ProductStock>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.HasIndex(x => x.ProductId).IsUnique();

            entity.Property(x => x.ProductName)
                .HasMaxLength(150)
                .IsRequired();

            //entity.Property(x => x.RowVersion)
            //    .IsRowVersion();
        });

        modelBuilder.Entity<InventoryReservation>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.HasIndex(x => new { x.OrderId, x.ProductId })
                .IsUnique();

            entity.Property(x => x.Status)
                .HasMaxLength(30)
                .IsRequired();
        });
    }
}