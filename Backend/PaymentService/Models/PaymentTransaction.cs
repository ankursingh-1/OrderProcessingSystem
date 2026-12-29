namespace PaymentService.Models;

public class PaymentTransaction
{
    public Guid Id { get; set; }

    public Guid OrderId { get; set; }

    public decimal Amount { get; set; }

    public string IdempotencyKey { get; set; } = string.Empty;

    public string Status { get; set; } = "Pending";

    public string TransactionReference { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}