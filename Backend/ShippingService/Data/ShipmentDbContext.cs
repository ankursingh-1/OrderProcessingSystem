using Microsoft.EntityFrameworkCore;
using ShippingService.Models;

namespace ShippingService.Data;

public class ShipmentDbContext : DbContext
{
    public ShipmentDbContext(DbContextOptions<ShipmentDbContext> options)
        : base(options)
    {
    }

    public DbSet<Shipment> Shipments => Set<Shipment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Shipment>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.HasIndex(x => x.OrderId).IsUnique();

            entity.HasIndex(x => x.TrackingNumber).IsUnique();

            entity.Property(x => x.CustomerName).HasMaxLength(150);

            entity.Property(x => x.ShippingAddress).HasMaxLength(300);

            entity.Property(x => x.TrackingNumber)
                .IsRequired()
                .HasMaxLength(100);

            entity.Property(x => x.Status)
                .IsRequired()
                .HasMaxLength(30);
        });
    }
}