using EventBus.Data;
using EventBus.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventBus.Controllers;

[ApiController]
[Route("api/[controller]")]
public class EventsController : ControllerBase
{
    private readonly EventBusDbContext _context;

    public EventsController(EventBusDbContext context)
    {
        _context = context;
    }

    // PUBLISH EVENT
    [HttpPost("publish")]
    public async Task<IActionResult> PublishEvent(EventPublishRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.EventType) ||
            string.IsNullOrWhiteSpace(request.Payload))
        {
            return BadRequest("Event type and payload are required.");
        }

        var eventMessage = new EventMessage
        {
            Id = request.EventId == Guid.Empty
                ? Guid.NewGuid()
                : request.EventId,

            EventType = request.EventType,
            Payload = request.Payload,
            Status = "Pending",
            Attempts = 0,
            CreatedAt = DateTime.UtcNow
        };

        var exists = await _context.EventMessages
            .AnyAsync(x => x.Id == eventMessage.Id);

        if (exists)
            return Ok(new
            {
                message = "Event already published.",
                eventId = eventMessage.Id
            });

        _context.EventMessages.Add(eventMessage);
        await _context.SaveChangesAsync();

        return Accepted(new
        {
            message = "Event published successfully.",
            eventId = eventMessage.Id,
            status = eventMessage.Status
        });
    }

    // GET ALL EVENTS
    [HttpGet]
    public async Task<IActionResult> GetEvents()
    {
        var events = await _context.EventMessages
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync();

        return Ok(events);
    }
}

public class EventPublishRequest
{
    public Guid EventId { get; set; }

    public string EventType { get; set; } = string.Empty;

    public string Payload { get; set; } = string.Empty;
}