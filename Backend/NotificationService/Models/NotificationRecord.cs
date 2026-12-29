namespace NotificationService.Models;

public class NotificationRecord
{
    public Guid Id { get; set; }

    public Guid EventId { get; set; }

    public Guid OrderId { get; set; }

    public string CustomerEmail { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public string Status { get; set; } = "Sent";

    public int Attempts { get; set; } = 1;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}