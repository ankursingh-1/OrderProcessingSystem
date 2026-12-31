using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShippingService.Data;
using ShippingService.Models;
using System.Net.Http.Json;
using System.Text.Json;

namespace ShippingService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ShipmentController : ControllerBase
{
    private readonly ShipmentDbContext _context;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;

    public ShipmentController(
        ShipmentDbContext context,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration)
    {
        _context = context;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
    }

    // CREATE SHIPMENT
    [HttpPost("create")]
    public async Task<IActionResult> CreateShipment(
        ShipmentRequest request)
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

    // GET ALL SHIPMENTS
    [HttpGet]
    public async Task<IActionResult> GetShipments()
    {
        var shipments = await _context.Shipments
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync();

        return Ok(shipments);
    }

    // GET SHIPMENT BY ORDER ID
    [HttpGet("{orderId:guid}")]
    public async Task<IActionResult> GetShipment(Guid orderId)
    {
        var shipment = await _context.Shipments
            .FirstOrDefaultAsync(x => x.OrderId == orderId);

        return shipment == null
            ? NotFound("Shipment not found.")
            : Ok(shipment);
    }

    // DISPATCH SHIPMENT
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

    // DELIVER SHIPMENT
    [HttpPut("{id:guid}/deliver")]
    public async Task<IActionResult> Deliver(Guid id)
    {
        var shipment = await _context.Shipments.FindAsync(id);

        if (shipment == null)
            return NotFound();

        if (shipment.Status != "Dispatched")
            return BadRequest(
                "Shipment must be dispatched first.");

        shipment.Status = "Delivered";
        shipment.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return Ok(shipment);
    }

    // EVENT CONSUMER: INVENTORY CONFIRMED
    [HttpPost("/api/events/inventory-confirmed")]
    public async Task<IActionResult> HandleInventoryConfirmed(
        InventoryConfirmedEvent request)
    {
        if (request.OrderId == Guid.Empty ||
            string.IsNullOrWhiteSpace(request.CustomerName) ||
            string.IsNullOrWhiteSpace(request.CustomerEmail) ||
            string.IsNullOrWhiteSpace(request.ShippingAddress))
        {
            return BadRequest(
                "Invalid InventoryConfirmed event.");
        }

        var shipmentRequest = new ShipmentRequest
        {
            OrderId = request.OrderId,
            CustomerName = request.CustomerName,
            ShippingAddress = request.ShippingAddress
        };

        var result = await CreateShipment(shipmentRequest);

        if (result is not OkObjectResult okResult)
            return result;

        var shipment = okResult.Value as Shipment;

        if (shipment == null)
            return StatusCode(
                500,
                "Shipment result unavailable.");

        var payload = JsonSerializer.Serialize(new
        {
            eventId = shipment.Id,
            orderId = shipment.OrderId,
            shipmentId = shipment.Id,
            trackingNumber = shipment.TrackingNumber,
            status = shipment.Status,
            customerName = request.CustomerName,
            customerEmail = request.CustomerEmail
        });

        var eventBusUrl =
            _configuration["ServiceUrls:EventBus"];

        if (string.IsNullOrWhiteSpace(eventBusUrl))
        {
            return StatusCode(
                500,
                "EventBus URL is not configured.");
        }

        var client = _httpClientFactory.CreateClient();

        var response = await client.PostAsJsonAsync(
            $"{eventBusUrl.TrimEnd('/')}/api/Events/publish",
            new
            {
                EventId = shipment.Id,
                EventType = "ShipmentCreated",
                Payload = payload
            });

        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync();

            return StatusCode(
                502,
                $"EventBus publish failed: {error}");
        }

        return Ok(new
        {
            message = "Shipment created successfully.",
            shipmentId = shipment.Id,
            trackingNumber = shipment.TrackingNumber,
            nextEvent = "ShipmentCreated"
        });
    }
}

// SHIPMENT REQUEST DTO
public class ShipmentRequest
{
    public Guid OrderId { get; set; }

    public string CustomerName { get; set; } = string.Empty;

    public string ShippingAddress { get; set; } = string.Empty;
}

// INVENTORY CONFIRMED EVENT DTO
public class InventoryConfirmedEvent
{
    public Guid OrderId { get; set; }

    public string CustomerName { get; set; } = string.Empty;

    public string CustomerEmail { get; set; } = string.Empty;

    public string ShippingAddress { get; set; } = string.Empty;
}