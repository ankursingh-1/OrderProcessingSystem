using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrderService.Data;
using OrderService.DTOs;
using OrderService.Models;
using System.Net.Http.Json;

namespace OrderService.Controllers;

[Route("api/[controller]")]
[ApiController]
public class OrdersController : ControllerBase
{
    private readonly OrderDbContext _context;
    private readonly IHttpClientFactory _httpClientFactory;

    public OrdersController(OrderDbContext context,IHttpClientFactory httpClientFactory)
    {
        _context = context;
        _httpClientFactory = httpClientFactory;
    }

    // CREATE ORDER
    [HttpPost]
    public async Task<IActionResult> CreateOrder(CreateOrderRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.CustomerName) ||
            string.IsNullOrWhiteSpace(request.CustomerEmail))
        {
            return BadRequest("Customer details are required.");
        }

        if (request.Items == null || !request.Items.Any())
            return BadRequest("Order must contain at least one item.");

        if (request.Items.Any(x =>
            x.ProductId == Guid.Empty ||
            string.IsNullOrWhiteSpace(x.ProductName) ||
            x.Quantity <= 0 ||
            x.UnitPrice < 0))
        {
            return BadRequest("Invalid order item details.");
        }
        if (string.IsNullOrWhiteSpace(request.ShippingAddress))
        {
            return BadRequest("Shipping address is required.");
        }

        var order = new Order
        {
            Id = Guid.NewGuid(),
            CustomerName = request.CustomerName,
            CustomerEmail = request.CustomerEmail,
            ShippingAddress = request.ShippingAddress,
            Status = OrderStatus.Pending,
            CreatedAt = DateTime.UtcNow,
            Items = request.Items.Select(item => new OrderItem
            {
                Id = Guid.NewGuid(),
                ProductId = item.ProductId,
                ProductName = item.ProductName,
                Quantity = item.Quantity,
                UnitPrice = item.UnitPrice
            }).ToList()
        };

        order.TotalAmount = order.Items.Sum(x => x.Quantity * x.UnitPrice);

        order.History.Add(new OrderHistory
        {
            Id = Guid.NewGuid(),
            Status = OrderStatus.Pending.ToString(),
            Message = "Order created successfully.",
            CreatedAt = DateTime.UtcNow
        });

        _context.Orders.Add(order);

        await _context.SaveChangesAsync();

        // Publish OrderCreated Event
        try
        {
            var client = _httpClientFactory.CreateClient();

            var payload = new
            {
                orderId = order.Id,
                customerName = order.CustomerName,
                customerEmail = order.CustomerEmail,
                shippingAddress = order.ShippingAddress,
                amount = order.TotalAmount,
                simulatePaymentSuccess = request.SimulatePaymentSuccess,
                items = order.Items.Select(item => new
                {
                    productId = item.ProductId,
                    quantity = item.Quantity,
                    productName = item.ProductName,
                    unitPrice = item.UnitPrice
                }).ToList()
            };

            var eventPayload = System.Text.Json.JsonSerializer.Serialize(payload);

            var eventResponse = await client.PostAsJsonAsync(
                "https://localhost:7221/api/Events/publish",
                new
                {
                    EventType = "OrderCreated",
                    Payload = eventPayload
                });

            eventResponse.EnsureSuccessStatusCode();
        }
        catch (HttpRequestException ex)
        {
            return StatusCode(503, new
            {
                message = "Order saved, but event publishing failed.",
                orderId = order.Id,
                error = ex.Message
            });
        }

        return CreatedAtAction(
            nameof(GetOrderById),
            new { id = order.Id },
            order);
    }

    // GET ALL ORDERS
    [HttpGet]
    public async Task<IActionResult> GetAllOrders()
    {
        var orders = await _context.Orders
            .Include(x => x.Items)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync();

        return Ok(orders);
    }

    // GET ORDER BY ID
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetOrderById(Guid id)
    {
        var order = await _context.Orders
            .Include(x => x.Items)
            .Include(x => x.History)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (order == null)
            return NotFound("Order not found.");

        return Ok(order);
    }

    // HANDLE PAYMENT FAILED EVENT
    [HttpPost("/api/events/payment-failed")]
    public async Task<IActionResult> HandlePaymentFailed(
    [FromBody] PaymentFailedEvent request,
    CancellationToken cancellationToken)
    {
        if (request.OrderId == Guid.Empty)
            return BadRequest("Invalid PaymentFailed event.");

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable,
                cancellationToken);

        var order = await _context.Orders
            .AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == request.OrderId,
                cancellationToken);

        if (order == null)
            return NotFound("Order not found.");

        var alreadyProcessed = await _context.OrderHistories
            .AnyAsync(
                x => x.OrderId == request.OrderId &&
                     x.Status == "PaymentFailed",
                cancellationToken);

        if (alreadyProcessed)
        {
            await transaction.CommitAsync(cancellationToken);
            return Ok("Payment failure already processed.");
        }

        if (order.Status == OrderStatus.Confirmed ||
            order.Status == OrderStatus.Shipped ||
            order.Status == OrderStatus.Delivered ||
            order.Status == OrderStatus.Cancelled)
        {
            return Conflict("Order cannot be marked as failed.");
        }

        var updated = await _context.Orders
            .Where(x => x.Id == request.OrderId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Status, OrderStatus.Failed)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow),
                cancellationToken);

        if (updated != 1)
            return NotFound("Order not found.");

        _context.OrderHistories.Add(new OrderHistory
        {
            Id = Guid.NewGuid(),
            OrderId = request.OrderId,
            Status = "PaymentFailed",
            Message = "Payment failed. Order marked as failed.",
            CreatedAt = DateTime.UtcNow
        });

        await _context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return Ok(new
        {
            message = "Order marked as failed.",
            orderId = request.OrderId,
            status = OrderStatus.Failed.ToString()
        });
    }

    public class PaymentFailedEvent
    {
        public Guid OrderId { get; set; }
        public Guid PaymentId { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    // HANDLE SHIPMENT CREATED EVENT
    [HttpPost("/api/events/shipment-created")]
    public async Task<IActionResult> HandleShipmentCreated(
        [FromBody] ShipmentCreatedEvent request,
        CancellationToken cancellationToken)
    {
        if (request.EventId == Guid.Empty ||
            request.OrderId == Guid.Empty ||
            string.IsNullOrWhiteSpace(request.TrackingNumber))
        {
            return BadRequest("Invalid ShipmentCreated event.");
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync(
                System.Data.IsolationLevel.Serializable,
                cancellationToken);

        var orderExists = await _context.Orders
            .AnyAsync(x => x.Id == request.OrderId, cancellationToken);

        if (!orderExists)
            return NotFound("Order not found.");

        // Duplicate event protection
        var alreadyProcessed = await _context.OrderHistories
            .AnyAsync(x =>
                x.OrderId == request.OrderId &&
                x.Status == "ShipmentCreated",
                cancellationToken);

        if (alreadyProcessed)
        {
            await transaction.CommitAsync(cancellationToken);

            return Ok(new
            {
                message = "Shipment event already processed.",
                orderId = request.OrderId,
                status = OrderStatus.Confirmed.ToString()
            });
        }

        // Update order without tracked entity update
        var updated = await _context.Orders
            .Where(x => x.Id == request.OrderId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Status, OrderStatus.Confirmed)
                .SetProperty(x => x.UpdatedAt, DateTime.UtcNow),
                cancellationToken);

        if (updated != 1)
            return NotFound("Order not found.");

        // Save order history
        _context.OrderHistories.Add(new OrderHistory
        {
            Id = Guid.NewGuid(),
            OrderId = request.OrderId,
            Status = "ShipmentCreated",
            Message =
                $"Shipment created successfully. Tracking: {request.TrackingNumber}",
            CreatedAt = DateTime.UtcNow
        });

        await _context.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return Ok(new
        {
            message = "Order status updated successfully.",
            orderId = request.OrderId,
            status = OrderStatus.Confirmed.ToString(),
            trackingNumber = request.TrackingNumber
        });
    }

    // EVENT DTO
    public class ShipmentCreatedEvent
    {
        public Guid EventId { get; set; }
        public Guid OrderId { get; set; }
        public string TrackingNumber { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerEmail { get; set; } = string.Empty;
    }

    // CANCEL ORDER
    [HttpPut("{id:guid}/cancel")]
    public async Task<IActionResult> CancelOrder(Guid id)
    {
        var order = await _context.Orders
            .Include(x => x.History)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (order == null)
            return NotFound("Order not found.");

        if (order.Status != OrderStatus.Pending)
            return BadRequest("Only pending orders can be cancelled.");

        order.Status = OrderStatus.Cancelled;
        order.UpdatedAt = DateTime.UtcNow;

        order.History.Add(new OrderHistory
        {
            Id = Guid.NewGuid(),
            Status = OrderStatus.Cancelled.ToString(),
            Message = "Order cancelled.",
            CreatedAt = DateTime.UtcNow
        });

        await _context.SaveChangesAsync();

        return Ok(new
        {
            message = "Order cancelled successfully.",
            orderId = order.Id,
            status = order.Status.ToString()
        });
    }

    // PROCESS ORDER - SAGA WORKFLOW
    [HttpPost("{id:guid}/process")]
    public async Task<IActionResult> ProcessOrder(Guid id,
        [FromQuery] bool simulatePaymentSuccess = true)
    {
        var order = await _context.Orders
            .Include(x => x.Items)
            .Include(x => x.History)
            .FirstOrDefaultAsync(x => x.Id == id);

        if (order == null)
            return NotFound("Order not found.");

        if (order.Status != OrderStatus.Pending)
            return BadRequest($"Order cannot be processed. Current status: {order.Status}");

        void AddHistory(string status, string message)
        {
            order.History.Add(new OrderHistory
            {
                Id = Guid.NewGuid(),
                Status = status,
                Message = message,
                CreatedAt = DateTime.UtcNow
            });
        }

        var inventoryClient = _httpClientFactory.CreateClient("InventoryService");
        var paymentClient = _httpClientFactory.CreateClient("PaymentService");
        var shippingClient = _httpClientFactory.CreateClient("ShippingService");
        var notificationClient = _httpClientFactory.CreateClient("NotificationService");

        // 1. RESERVE INVENTORY
        order.Status = OrderStatus.InventoryReserved;
        AddHistory("InventoryReserved", "Inventory reservation started.");

        try
        {
            var inventoryResponse = await inventoryClient.PostAsJsonAsync("api/inventory/reserve",
                new
                {
                    orderId = order.Id,
                    items = order.Items.Select(x => new
                    {
                        productId = x.ProductId,
                        quantity = x.Quantity
                    })
                });

            if (!inventoryResponse.IsSuccessStatusCode)
            {
                order.Status = OrderStatus.Cancelled;
                AddHistory("InventoryReservationFailed", "Inventory reservation failed.");

                await _context.SaveChangesAsync();

                return BadRequest("Insufficient inventory. Order cancelled.");
            }

            AddHistory("InventoryReserved", "Inventory reserved successfully.");

            // 2. PROCESS PAYMENT
            order.Status = OrderStatus.PaymentProcessing;

            var paymentResponse = await paymentClient.PostAsJsonAsync(
                "api/payment/process",
                new
                {
                    orderId = order.Id,
                    amount = order.TotalAmount,
                    idempotencyKey = order.Id.ToString(),
                    simulateSuccess = simulatePaymentSuccess
                });

            if (!paymentResponse.IsSuccessStatusCode)
            {
                await inventoryClient.PostAsync(
                    $"api/inventory/release/{order.Id}", null);

                order.Status = OrderStatus.Cancelled;
                AddHistory("PaymentFailed", "Payment failed. Inventory released.");

                await _context.SaveChangesAsync();

                return BadRequest("Payment failed. Order cancelled.");
            }

            var payment = await paymentResponse.Content
                .ReadFromJsonAsync<PaymentResult>();

            if (payment == null || payment.Status != "Successful")
            {
                await inventoryClient.PostAsync(
                    $"api/inventory/release/{order.Id}", null);

                order.Status = OrderStatus.Cancelled;
                AddHistory("PaymentFailed", "Payment was unsuccessful. Inventory released.");

                await _context.SaveChangesAsync();

                return BadRequest("Payment failed. Order cancelled.");
            }

            AddHistory("PaymentAuthorized", "Payment successful.");

            // 3. CONFIRM INVENTORY
            var confirmResponse = await inventoryClient.PostAsync(
                $"api/inventory/confirm/{order.Id}", null);

            if (!confirmResponse.IsSuccessStatusCode)
            {
                await paymentClient.PostAsync(
                    $"api/payment/{payment.Id}/refund", null);

                await inventoryClient.PostAsync(
                    $"api/inventory/release/{order.Id}", null);

                order.Status = OrderStatus.Cancelled;
                AddHistory("PaymentRefunded", "Inventory confirmation failed. Payment refunded.");

                await _context.SaveChangesAsync();

                return BadRequest("Inventory confirmation failed. Payment refunded.");
            }

            // 4. CONFIRM ORDER
            order.Status = OrderStatus.Confirmed;
            order.UpdatedAt = DateTime.UtcNow;

            AddHistory("OrderConfirmed", "Order confirmed successfully.");

            await _context.SaveChangesAsync();

            // 5. CREATE SHIPMENT (RETRY 3 TIMES)
            HttpResponseMessage? shipmentResponse = null;

            for (int attempt = 1; attempt <= 3; attempt++)
            {
                try
                {
                    shipmentResponse = await shippingClient.PostAsJsonAsync(
                        "api/shipment/create",
                        new
                        {
                            orderId = order.Id,
                            customerName = order.CustomerName,
                            shippingAddress = order.ShippingAddress
                        });

                    if (shipmentResponse.IsSuccessStatusCode)
                        break;
                }
                catch (HttpRequestException)
                {
                    // Retry shipment creation.
                }

                await Task.Delay(1000 * attempt);
            }

            if (shipmentResponse == null || !shipmentResponse.IsSuccessStatusCode)
            {
                AddHistory("ShipmentPending", "Shipment creation failed after 3 attempts.");
                await _context.SaveChangesAsync();

                return Ok(new
                {
                    message = "Order confirmed. Shipment pending retry.",
                    orderId = order.Id,
                    status = order.Status.ToString()
                });
            }

            AddHistory("ShipmentCreated", "Shipment created successfully.");

            // 6. SEND NOTIFICATION RECORD
            try
            {
                await notificationClient.PostAsJsonAsync(
                    "api/notification/send",
                    new
                    {
                        eventId = order.Id,
                        orderId = order.Id,
                        customerEmail = order.CustomerEmail,
                        type = "OrderConfirmed",
                        message = "Your order has been confirmed and shipment created."
                    });

                AddHistory("NotificationSent", "Order notification recorded.");
            }
            catch (HttpRequestException)
            {
                AddHistory("NotificationFailed", "Notification service unavailable.");
            }

            await _context.SaveChangesAsync();

            return Ok(new
            {
                message = "Order processed successfully.",
                orderId = order.Id,
                status = order.Status.ToString()
            });
        }
        catch (HttpRequestException ex)
        {
            order.Status = OrderStatus.Failed;
            AddHistory("ProcessingFailed", ex.Message);

            await _context.SaveChangesAsync();

            return StatusCode(503, "A dependent service is unavailable.");
        }
    }

    private class PaymentResult
    {
        public Guid Id { get; set; }
        public string Status { get; set; } = string.Empty;
    }
}