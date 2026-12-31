using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NotificationService.Data;
using NotificationService.Models;

namespace NotificationService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class NotificationController : ControllerBase
{
    private readonly NotificationDbContext _context;

    public NotificationController(NotificationDbContext context)
    {
        _context = context;
    }

    // SEND NOTIFICATION
    [HttpPost("send")]
    public async Task<IActionResult> SendNotification(
        NotificationRequest request)
    {
        if (request.EventId == Guid.Empty ||
            request.OrderId == Guid.Empty ||
            string.IsNullOrWhiteSpace(request.CustomerEmail) ||
            string.IsNullOrWhiteSpace(request.Type) ||
            string.IsNullOrWhiteSpace(request.Message))
        {
            return BadRequest("Invalid notification details.");
        }

        var existing = await _context.Notifications
            .FirstOrDefaultAsync(x => x.EventId == request.EventId);

        if (existing != null)
            return Ok(existing);

        var notification = new NotificationRecord
        {
            Id = Guid.NewGuid(),
            EventId = request.EventId,
            OrderId = request.OrderId,
            CustomerEmail = request.CustomerEmail,
            Type = request.Type,
            Message = request.Message,
            Status = "Sent",
            Attempts = 1
        };

        _context.Notifications.Add(notification);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            var duplicate = await _context.Notifications
                .FirstOrDefaultAsync(x => x.EventId == request.EventId);

            if (duplicate != null)
                return Ok(duplicate);

            throw;
        }

        return Ok(notification);
    }

    // GET NOTIFICATIONS
    [HttpGet]
    public async Task<IActionResult> GetNotifications()
    {
        return Ok(await _context.Notifications
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync());
    }

    // GET NOTIFICATIONS BY ORDER
    [HttpGet("order/{orderId:guid}")]
    public async Task<IActionResult> GetByOrder(Guid orderId)
    {
        return Ok(await _context.Notifications
            .Where(x => x.OrderId == orderId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync());
    }

    // EVENT CONSUMER: SHIPMENT CREATED
    [HttpPost("/api/events/shipment-created")]
    public async Task<IActionResult> HandleShipmentCreated(
        ShipmentCreatedEvent request)
    {
        if (request.EventId == Guid.Empty ||
            request.OrderId == Guid.Empty ||
            string.IsNullOrWhiteSpace(request.CustomerEmail))
        {
            return BadRequest("Invalid ShipmentCreated event.");
        }

        var notificationRequest = new NotificationRequest
        {
            EventId = request.EventId,
            OrderId = request.OrderId,
            CustomerEmail = request.CustomerEmail,
            Type = "ShipmentCreated",
            Message =
                $"Your order shipment has been created. Tracking Number: {request.TrackingNumber}"
        };

        var result = await SendNotification(notificationRequest);

        return result;
    }
}

// NOTIFICATION REQUEST
public class NotificationRequest
{
    public Guid EventId { get; set; }

    public Guid OrderId { get; set; }

    public string CustomerEmail { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;
}

// SHIPMENT EVENT DTO
public class ShipmentCreatedEvent
{
    public Guid EventId { get; set; }

    public Guid OrderId { get; set; }

    public string CustomerEmail { get; set; } = string.Empty;

    public string TrackingNumber { get; set; } = string.Empty;
}