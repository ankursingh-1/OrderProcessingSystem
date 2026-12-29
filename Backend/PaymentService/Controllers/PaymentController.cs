using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PaymentService.Data;
using PaymentService.Models;

namespace PaymentService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PaymentController : ControllerBase
{
    private readonly PaymentDbContext _context;

    public PaymentController(PaymentDbContext context)
    {
        _context = context;
    }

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
            .FirstOrDefaultAsync(x => x.IdempotencyKey == request.IdempotencyKey);

        if (existing != null)
        {
            if (existing.OrderId != request.OrderId ||
                existing.Amount != request.Amount)
                return Conflict("Idempotency key already used for another payment.");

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
                .FirstOrDefaultAsync(x =>
                    x.IdempotencyKey == request.IdempotencyKey);

            if (duplicate != null)
                return Ok(duplicate);

            throw;
        }

        return Ok(payment);
    }

    [HttpGet("order/{orderId:guid}")]
    public async Task<IActionResult> GetPayment(Guid orderId)
    {
        var payments = await _context.PaymentTransactions
            .Where(x => x.OrderId == orderId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync();

        return Ok(payments);
    }

    [HttpPost("{id:guid}/refund")]
    public async Task<IActionResult> RefundPayment(Guid id)
    {
        var payment = await _context.PaymentTransactions
            .FirstOrDefaultAsync(x => x.Id == id);

        if (payment == null)
            return NotFound("Payment not found.");

        if (payment.Status != "Successful")
            return BadRequest("Only successful payments can be refunded.");

        payment.Status = "Refunded";
        payment.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        return Ok(payment);
    }
}

public class PaymentRequest
{
    public Guid OrderId { get; set; }

    public decimal Amount { get; set; }

    public string IdempotencyKey { get; set; } = string.Empty;

    public bool SimulateSuccess { get; set; }
}