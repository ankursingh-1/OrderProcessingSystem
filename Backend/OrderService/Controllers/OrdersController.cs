using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrderService.Data;
using OrderService.DTOs;
using OrderService.Models;

namespace OrderService.Controllers;

[Route("api/[controller]")]
[ApiController]
public class OrdersController : ControllerBase
{
    private readonly OrderDbContext _context;

    public OrdersController(OrderDbContext context)
    {
        _context = context;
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

        var order = new Order
        {
            Id = Guid.NewGuid(),
            CustomerName = request.CustomerName,
            CustomerEmail = request.CustomerEmail,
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
}