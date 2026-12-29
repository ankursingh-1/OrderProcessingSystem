using Microsoft.EntityFrameworkCore;
using NotificationService.Models;

namespace NotificationService.Data;

public class NotificationDbContext : DbContext
{
    public NotificationDbContext(
        DbContextOptions<NotificationDbContext> options)
        : base(options)
    {
    }

    public DbSet<NotificationRecord> Notifications => Set<NotificationRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<NotificationRecord>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.HasIndex(x => x.EventId).IsUnique();

            entity.Property(x => x.CustomerEmail)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(x => x.Type)
                .IsRequired()
                .HasMaxLength(50);

            entity.Property(x => x.Message)
                .HasMaxLength(1000);

            entity.Property(x => x.Status)
                .HasMaxLength(30);
        });
    }
}