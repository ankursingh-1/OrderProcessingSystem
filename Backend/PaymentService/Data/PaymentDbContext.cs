using Microsoft.EntityFrameworkCore;
using PaymentService.Models;

namespace PaymentService.Data;

public class PaymentDbContext : DbContext
{
    public PaymentDbContext(DbContextOptions<PaymentDbContext> options)
        : base(options)
    {
    }

    public DbSet<PaymentTransaction> PaymentTransactions => Set<PaymentTransaction>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PaymentTransaction>(entity =>
        {
            entity.HasKey(x => x.Id);

            entity.HasIndex(x => x.IdempotencyKey).IsUnique();

            entity.Property(x => x.Amount).HasPrecision(18, 2);

            entity.Property(x => x.Status).HasMaxLength(30);

            entity.Property(x => x.TransactionReference).HasMaxLength(100);

            entity.Property(x => x.IdempotencyKey)
                .IsRequired()
                .HasMaxLength(100);
        });
    }
}