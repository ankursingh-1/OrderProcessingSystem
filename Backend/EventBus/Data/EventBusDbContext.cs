using EventBus.Models;
using Microsoft.EntityFrameworkCore;

namespace EventBus.Data;

public class EventBusDbContext : DbContext
{
    public EventBusDbContext(
        DbContextOptions<EventBusDbContext> options)
        : base(options)
    {
    }

    public DbSet<EventMessage> EventMessages => Set<EventMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<EventMessage>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.Property(x => x.EventType)
                .HasMaxLength(150)
                .IsRequired();

            entity.Property(x => x.Status)
                .HasMaxLength(30)
                .IsRequired();

            entity.HasIndex(x => new { x.Status, x.NextAttemptAt });
        });
    }
}