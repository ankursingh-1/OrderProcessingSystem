using InventoryService.Data;
using InventoryService.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Net.Http.Json;
using System.Text.Json;

namespace InventoryService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class InventoryController : ControllerBase
{
    private readonly InventoryDbContext _context;
    private readonly IHttpClientFactory _httpClientFactory;

    public InventoryController(
        InventoryDbContext context,
        IHttpClientFactory httpClientFactory)
    {
        _context = context;
        _httpClientFactory = httpClientFactory;
    }

    [HttpPost("products")]
    public async Task<IActionResult> AddProduct(ProductStock product)
    {
        if (product.ProductId == Guid.Empty ||
            string.IsNullOrWhiteSpace(product.ProductName) ||
            product.AvailableQuantity < 0)
            return BadRequest("Invalid product details.");

        if (await _context.ProductStocks.AnyAsync(
            x => x.ProductId == product.ProductId))
            return Conflict("Product already exists.");

        var stock = new ProductStock
        {
            Id = Guid.NewGuid(),
            ProductId = product.ProductId,
            ProductName = product.ProductName,
            AvailableQuantity = product.AvailableQuantity
        };

        _context.ProductStocks.Add(stock);
        await _context.SaveChangesAsync();

        return Ok(stock);
    }

    [HttpGet("products")]
    public async Task<IActionResult> GetInventory()
    {
        return Ok(await _context.ProductStocks.ToListAsync());
    }

    [HttpPost("reserve")]
    public async Task<IActionResult> ReserveStock(
        ReserveStockRequest request)
    {
        if (request.OrderId == Guid.Empty ||
            request.Items == null ||
            request.Items.Count == 0 ||
            request.Items.Any(x =>
                x.ProductId == Guid.Empty || x.Quantity <= 0) ||
            request.Items.GroupBy(x => x.ProductId)
                .Any(g => g.Count() > 1))
        {
            return BadRequest("Invalid reservation request.");
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable);

        try
        {
            var existing = await _context.InventoryReservations
                .Where(x => x.OrderId == request.OrderId)
                .ToListAsync();

            if (existing.Count > 0)
            {
                var sameRequest =
                    existing.Count == request.Items.Count &&
                    request.Items.All(item =>
                        existing.Any(r =>
                            r.ProductId == item.ProductId &&
                            r.Quantity == item.Quantity));

                if (!sameRequest)
                    return Conflict(
                        "Order already has a different reservation.");

                await transaction.CommitAsync();

                return Ok(new
                {
                    message = "Reservation already processed.",
                    reservations = existing
                });
            }

            var reservations = new List<InventoryReservation>();

            foreach (var item in request.Items)
            {
                var stock = await _context.ProductStocks
                    .FirstOrDefaultAsync(
                        x => x.ProductId == item.ProductId);

                if (stock == null ||
                    stock.AvailableQuantity < item.Quantity)
                {
                    await transaction.RollbackAsync();

                    return BadRequest(
                        $"Insufficient stock for product {item.ProductId}.");
                }

                stock.AvailableQuantity -= item.Quantity;
                stock.ReservedQuantity += item.Quantity;
                stock.UpdatedAt = DateTime.UtcNow;

                reservations.Add(new InventoryReservation
                {
                    Id = Guid.NewGuid(),
                    OrderId = request.OrderId,
                    ProductId = item.ProductId,
                    Quantity = item.Quantity,
                    Status = "Reserved"
                });
            }

            _context.InventoryReservations.AddRange(reservations);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return Ok(new
            {
                message = "Inventory reserved successfully.",
                reservations
            });
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync();
            return Conflict("Stock changed. Please retry.");
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    [HttpPost("release/{orderId:guid}")]
    public async Task<IActionResult> ReleaseStock(Guid orderId)
    {
        var reservations = await _context.InventoryReservations
            .Where(x =>
                x.OrderId == orderId && x.Status == "Reserved")
            .ToListAsync();

        if (!reservations.Any())
        {
            var released = await _context.InventoryReservations
                .AnyAsync(x =>
                    x.OrderId == orderId && x.Status == "Released");

            return released
                ? Ok("Inventory already released.")
                : NotFound("Active reservations not found.");
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        foreach (var reservation in reservations)
        {
            var stock = await _context.ProductStocks
                .FirstAsync(x =>
                    x.ProductId == reservation.ProductId);

            stock.AvailableQuantity += reservation.Quantity;
            stock.ReservedQuantity -= reservation.Quantity;
            stock.UpdatedAt = DateTime.UtcNow;

            reservation.Status = "Released";
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok("Inventory released successfully.");
    }

    [HttpPost("confirm/{orderId:guid}")]
    public async Task<IActionResult> ConfirmReservation(Guid orderId)
    {
        var reservations = await _context.InventoryReservations
            .Where(x =>
                x.OrderId == orderId && x.Status == "Reserved")
            .ToListAsync();

        if (!reservations.Any())
        {
            var confirmed = await _context.InventoryReservations
                .AnyAsync(x =>
                    x.OrderId == orderId && x.Status == "Confirmed");

            return confirmed
                ? Ok("Inventory already confirmed.")
                : NotFound("Active reservations not found.");
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        foreach (var reservation in reservations)
        {
            var stock = await _context.ProductStocks
                .FirstAsync(x =>
                    x.ProductId == reservation.ProductId);

            stock.ReservedQuantity -= reservation.Quantity;
            stock.UpdatedAt = DateTime.UtcNow;

            reservation.Status = "Confirmed";
        }

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok("Inventory confirmed successfully.");
    }

    // ORDER CREATED EVENT
    [HttpPost("/api/events/order-created")]
    public async Task<IActionResult> HandleOrderCreated(
        OrderCreatedEvent request)
    {
        if (request.OrderId == Guid.Empty ||
            request.Items == null ||
            request.Items.Count == 0 ||
            request.Amount <= 0 ||
            string.IsNullOrWhiteSpace(request.CustomerName) ||
            string.IsNullOrWhiteSpace(request.CustomerEmail) ||
            string.IsNullOrWhiteSpace(request.ShippingAddress))
        {
            return BadRequest("Invalid OrderCreated event.");
        }

        var reserveRequest = new ReserveStockRequest
        {
            OrderId = request.OrderId,
            Items = request.Items
        };

        var result = await ReserveStock(reserveRequest);

        if (result is not OkObjectResult)
            return result;

        var payload = JsonSerializer.Serialize(new
        {
            orderId = request.OrderId,
            amount = request.Amount,
            customerName = request.CustomerName,
            customerEmail = request.CustomerEmail,
            shippingAddress = request.ShippingAddress,
            simulateSuccess = request.SimulatePaymentSuccess,
            items = request.Items
        });

        var client = _httpClientFactory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "https://localhost:7221/api/Events/publish",
            new
            {
                EventType = "InventoryReserved",
                Payload = payload
            });

        response.EnsureSuccessStatusCode();

        return Ok(new
        {
            message = "Inventory reserved.",
            orderId = request.OrderId,
            nextEvent = "InventoryReserved"
        });
    }

    // PAYMENT AUTHORIZED EVENT
    [HttpPost("/api/events/payment-authorized")]
    public async Task<IActionResult> HandlePaymentAuthorized(
        PaymentAuthorizedEvent request)
    {
        if (request.OrderId == Guid.Empty ||
            request.PaymentId == Guid.Empty)
            return BadRequest("Invalid payment authorization event.");

        var reservations = await _context.InventoryReservations
            .Where(x =>
                x.OrderId == request.OrderId &&
                x.Status == "Reserved")
            .ToListAsync();

        if (reservations.Any())
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync();

            foreach (var reservation in reservations)
            {
                var stock = await _context.ProductStocks
                    .FirstAsync(x =>
                        x.ProductId == reservation.ProductId);

                stock.ReservedQuantity -= reservation.Quantity;
                stock.UpdatedAt = DateTime.UtcNow;

                reservation.Status = "Confirmed";
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        else
        {
            var confirmed = await _context.InventoryReservations
                .AnyAsync(x =>
                    x.OrderId == request.OrderId &&
                    x.Status == "Confirmed");

            if (!confirmed)
                return NotFound("Reservation not found.");
        }

        var payload = JsonSerializer.Serialize(new
        {
            orderId = request.OrderId,
            paymentId = request.PaymentId,
            customerName = request.CustomerName,
            customerEmail = request.CustomerEmail,
            shippingAddress = request.ShippingAddress
        });

        var client = _httpClientFactory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "https://localhost:7221/api/Events/publish",
            new
            {
                EventType = "InventoryConfirmed",
                Payload = payload
            });

        response.EnsureSuccessStatusCode();

        return Ok(new
        {
            message = "Inventory confirmed.",
            nextEvent = "InventoryConfirmed"
        });
    }

    // PAYMENT FAILED EVENT
    [HttpPost("/api/events/payment-failed")]
    public async Task<IActionResult> HandlePaymentFailed(
        PaymentAuthorizedEvent request)
    {
        if (request.OrderId == Guid.Empty)
            return BadRequest("Invalid order ID.");

        var result = await ReleaseStock(request.OrderId);

        if (result is not OkObjectResult)
        {
            return result;
        }

        return Ok(new
        {
            message = "Inventory released after payment failure.",
            orderId = request.OrderId
        });
    }
}

// REQUEST DTOs

public class ReserveStockRequest
{
    public Guid OrderId { get; set; }

    public List<ReserveStockItem> Items { get; set; } = new();
}

public class ReserveStockItem
{
    public Guid ProductId { get; set; }

    public int Quantity { get; set; }
}

// EVENT DTOs

public class OrderCreatedEvent
{
    public Guid OrderId { get; set; }

    public decimal Amount { get; set; }

    public string CustomerName { get; set; } = string.Empty;

    public string CustomerEmail { get; set; } = string.Empty;

    public string ShippingAddress { get; set; } = string.Empty;

    public bool SimulatePaymentSuccess { get; set; } = true;

    public List<ReserveStockItem> Items { get; set; } = new();
}
public class PaymentAuthorizedEvent
{
    public Guid OrderId { get; set; }

    public Guid PaymentId { get; set; }

    public string CustomerName { get; set; } = string.Empty;

    public string CustomerEmail { get; set; } = string.Empty;

    public string ShippingAddress { get; set; } = string.Empty;
}