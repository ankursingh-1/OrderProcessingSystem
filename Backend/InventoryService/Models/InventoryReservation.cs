namespace InventoryService.Models;

public class InventoryReservation
{
    public Guid Id { get; set; }

    public Guid OrderId { get; set; }

    public Guid ProductId { get; set; }

    public int Quantity { get; set; }

    public string Status { get; set; } = "Reserved";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}