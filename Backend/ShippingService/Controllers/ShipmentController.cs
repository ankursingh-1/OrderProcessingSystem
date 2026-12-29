using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShippingService.Data;
using ShippingService.Models;

namespace ShippingService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ShipmentController : ControllerBase
{
    private readonly ShipmentDbContext _context;

    public ShipmentController(ShipmentDbContext context)
    {
        _context = context;
    }

    [HttpPost("create")]
    public async Task<IActionResult> CreateShipment(ShipmentRequest request)
    {
        if (request.OrderId == Guid.Empty ||
            string.IsNullOrWhiteSpace(request.CustomerName) ||
            string.IsNullOrWhiteSpace(request.ShippingAddress))
        {
            return BadRequest("Invalid shipment details.");
        }

        var existing = await _context.Shipments
            .FirstOrDefaultAsync(x => x.OrderId == request.OrderId);

        if (existing != null)
            return Ok(existing);

        var shipment = new Shipment
        {
            Id = Guid.NewGuid(),
            OrderId = request.OrderId,
            CustomerName = request.CustomerName,
            ShippingAddress = request.ShippingAddress,
            TrackingNumber = $"TRK-{Guid.NewGuid():N}",
            Status = "Created"
        };

        _context.Shipments.Add(shipment);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            var duplicate = await _context.Shipments
                .FirstOrDefaultAsync(x => x.OrderId == request.OrderId);

            if (duplicate != null)
                return Ok(duplicate);

            throw;
        }

        return Ok(shipment);
    }

    [HttpGet]
    public async Task<IActionResult> GetShipments()
    {
        return Ok(await _context.Shipments
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync());
    }

    [HttpGet("{orderId:guid}")]
    public async Task<IActionResult> GetShipment(Guid orderId)
    {
        var shipment = await _context.Shipments
            .FirstOrDefaultAsync(x => x.OrderId == orderId);

        return shipment == null
            ? NotFound("Shipment not found.")
            : Ok(shipment);
    }

    [HttpPut("{id:guid}/dispatch")]
    public async Task<IActionResult> Dispatch(Guid id)
    {
        var shipment = await _context.Shipments.FindAsync(id);

        if (shipment == null)
            return NotFound();

        if (shipment.Status != "Created")
            return BadRequest("Shipment cannot be dispatched.");

        shipment.Status = "Dispatched";
        shipment.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return Ok(shipment);
    }

    [HttpPut("{id:guid}/deliver")]
    public async Task<IActionResult> Deliver(Guid id)
    {
        var shipment = await _context.Shipments.FindAsync(id);

        if (shipment == null)
            return NotFound();

        if (shipment.Status != "Dispatched")
            return BadRequest("Shipment must be dispatched first.");

        shipment.Status = "Delivered";
        shipment.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return Ok(shipment);
    }
}

public class ShipmentRequest
{
    public Guid OrderId { get; set; }

    public string CustomerName { get; set; } = string.Empty;

    public string ShippingAddress { get; set; } = string.Empty;
}