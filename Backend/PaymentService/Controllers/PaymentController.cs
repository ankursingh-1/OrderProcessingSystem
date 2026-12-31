using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PaymentService.Data;
using PaymentService.Models;
using System.Net.Http.Json;
using System.Text.Json;

namespace PaymentService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PaymentController : ControllerBase
{
    private readonly PaymentDbContext _context;
    private readonly IHttpClientFactory _httpClientFactory;

    public PaymentController(
        PaymentDbContext context,
        IHttpClientFactory httpClientFactory)
    {
        _context = context;
        _httpClientFactory = httpClientFactory;
    }

    // PROCESS PAYMENT
    [HttpPost("process")]
    public async Task<IActionResult> ProcessPayment(PaymentRequest request)
    {
        if (request.OrderId == Guid.Empty ||
            request.Amount <= 0 ||
            string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            return BadRequest("Invalid payment details.");
        }

        var existing = await _context.PaymentTransactions
            .FirstOrDefaultAsync(
                x => x.IdempotencyKey == request.IdempotencyKey);

        if (existing != null)
        {
            if (existing.OrderId != request.OrderId ||
                existing.Amount != request.Amount)
            {
                return Conflict(
                    "Idempotency key already used for another payment.");
            }

            return Ok(existing);
        }

        var payment = new PaymentTransaction
        {
            Id = Guid.NewGuid(),
            OrderId = request.OrderId,
            Amount = request.Amount,
            IdempotencyKey = request.IdempotencyKey,
            Status = request.SimulateSuccess ? "Successful" : "Failed",
            TransactionReference = $"TXN-{Guid.NewGuid():N}",
            CreatedAt = DateTime.UtcNow
        };

        _context.PaymentTransactions.Add(payment);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            var duplicate = await _context.PaymentTransactions
                .FirstOrDefaultAsync(
                    x => x.IdempotencyKey == request.IdempotencyKey);

            if (duplicate != null)
                return Ok(duplicate);

            throw;
        }

        return Ok(payment);
    }

    // GET PAYMENT BY ORDER
    [HttpGet("order/{orderId:guid}")]
    public async Task<IActionResult> GetPayment(Guid orderId)
    {
        var payments = await _context.PaymentTransactions
            .Where(x => x.OrderId == orderId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync();

        return Ok(payments);
    }

    // REFUND PAYMENT
    [HttpPost("{id:guid}/refund")]
    public async Task<IActionResult> RefundPayment(Guid id)
    {
        var payment = await _context.PaymentTransactions
            .FirstOrDefaultAsync(x => x.Id == id);

        if (payment == null)
            return NotFound("Payment not found.");

        if (payment.Status != "Successful")
            return BadRequest(
                "Only successful payments can be refunded.");

        payment.Status = "Refunded";
        payment.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return Ok(payment);
    }

    // EVENT CONSUMER: INVENTORY RESERVED
    [HttpPost("/api/events/inventory-reserved")]
    public async Task<IActionResult> HandleInventoryReserved(
        InventoryReservedEvent request)
    {
        if (request.OrderId == Guid.Empty ||
            request.Amount <= 0 ||
            string.IsNullOrWhiteSpace(request.CustomerName) ||
            string.IsNullOrWhiteSpace(request.CustomerEmail) ||
            string.IsNullOrWhiteSpace(request.ShippingAddress))
        {
            return BadRequest("Invalid InventoryReserved event.");
        }

        var paymentRequest = new PaymentRequest
        {
            OrderId = request.OrderId,
            Amount = request.Amount,
            IdempotencyKey = $"ORDER-{request.OrderId}",
            SimulateSuccess = request.SimulateSuccess
        };

        var result = await ProcessPayment(paymentRequest);

        if (result is not OkObjectResult okResult)
            return result;

        var payment = okResult.Value as PaymentTransaction;

        if (payment == null)
            return StatusCode(500, "Payment result unavailable.");

        var eventType = payment.Status == "Successful"
            ? "PaymentAuthorized"
            : "PaymentFailed";

        var payload = JsonSerializer.Serialize(new
        {
            orderId = request.OrderId,
            paymentId = payment.Id,
            amount = payment.Amount,
            status = payment.Status,
            customerName = request.CustomerName,
            customerEmail = request.CustomerEmail,
            shippingAddress = request.ShippingAddress
        });

        var client = _httpClientFactory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "https://localhost:7221/api/Events/publish",
            new
            {
                EventType = eventType,
                Payload = payload
            });

        response.EnsureSuccessStatusCode();

        return Ok(new
        {
            message = "InventoryReserved event processed.",
            paymentId = payment.Id,
            paymentStatus = payment.Status,
            publishedEvent = eventType
        });
    }
}

// PAYMENT REQUEST DTO
public class PaymentRequest
{
    public Guid OrderId { get; set; }

    public decimal Amount { get; set; }

    public string IdempotencyKey { get; set; } = string.Empty;

    public bool SimulateSuccess { get; set; }
}

// INVENTORY RESERVED EVENT DTO
public class InventoryReservedEvent
{
    public Guid OrderId { get; set; }

    public decimal Amount { get; set; }

    public string CustomerName { get; set; } = string.Empty;

    public string CustomerEmail { get; set; } = string.Empty;

    public string ShippingAddress { get; set; } = string.Empty;

    public bool SimulateSuccess { get; set; } = true;
}