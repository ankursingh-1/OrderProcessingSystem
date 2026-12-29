namespace ShippingService.Models;

public class Shipment
{
    public Guid Id { get; set; }

    public Guid OrderId { get; set; }

    public string CustomerName { get; set; } = string.Empty;

    public string ShippingAddress { get; set; } = string.Empty;

    public string TrackingNumber { get; set; } = string.Empty;

    public string Status { get; set; } = "Created";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}