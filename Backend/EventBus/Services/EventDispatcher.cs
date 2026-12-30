using EventBus.Data;
using Microsoft.EntityFrameworkCore;
using System.Net.Http.Json;
using System.Text.Json;

namespace EventBus.Services;

public class EventDispatcher : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<EventDispatcher> _logger;

    public EventDispatcher(
        IServiceScopeFactory scopeFactory,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<EventDispatcher> logger)
    {
        _scopeFactory = scopeFactory;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation("Event Dispatcher started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessPendingEvents(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Dispatcher error.");
            }

            await Task.Delay(2000, stoppingToken);
        }
    }

    private async Task ProcessPendingEvents(
        CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<EventBusDbContext>();

        var events = await db.EventMessages
            .Where(x => x.Status == "Pending" ||
                (x.Status == "Failed" &&
                 x.Attempts < 3 &&
                 (x.NextAttemptAt == null ||
                  x.NextAttemptAt <= DateTime.UtcNow)))
            .OrderBy(x => x.CreatedAt)
            .Take(10)
            .ToListAsync(cancellationToken);

        foreach (var eventMessage in events)
        {
            try
            {
                eventMessage.Status = "Processing";
                eventMessage.Attempts++;

                await db.SaveChangesAsync(cancellationToken);

                var endpoint = GetEndpoint(eventMessage.EventType);

                if (string.IsNullOrWhiteSpace(endpoint))
                    throw new Exception("Event endpoint not configured.");

                var client = _httpClientFactory.CreateClient();

                var payload = JsonSerializer.Deserialize<JsonElement>(
                    eventMessage.Payload);

                var response = await client.PostAsJsonAsync(
                    endpoint, payload, cancellationToken);

                response.EnsureSuccessStatusCode();

                eventMessage.Status = "Processed";
                eventMessage.ProcessedAt = DateTime.UtcNow;
                eventMessage.ErrorMessage = null;
            }
            catch (Exception ex)
            {
                eventMessage.ErrorMessage = ex.Message;

                if (eventMessage.Attempts >= 3)
                {
                    eventMessage.Status = "DeadLetter";
                }
                else
                {
                    eventMessage.Status = "Failed";
                    eventMessage.NextAttemptAt =
                        DateTime.UtcNow.AddSeconds(10);
                }

                _logger.LogError(
                    ex, "Event {EventId} failed.", eventMessage.Id);
            }

            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private string? GetEndpoint(string eventType)
    {
        var service = eventType switch
        {
            "OrderCreated" => "InventoryService",
            "InventoryReserved" => "PaymentService",
            "PaymentAuthorized" => "InventoryService",
            "PaymentFailed" => "InventoryService",
            "InventoryConfirmed" => "ShippingService",
            "ShipmentCreated" => "NotificationService",
            _ => null
        };

        var path = eventType switch
        {
            "OrderCreated" => "api/events/order-created",
            "InventoryReserved" => "api/events/inventory-reserved",
            "PaymentAuthorized" => "api/events/payment-authorized",
            "PaymentFailed" => "api/events/payment-failed",
            "InventoryConfirmed" => "api/events/inventory-confirmed",
            "ShipmentCreated" => "api/events/shipment-created",
            _ => null
        };

        if (service == null || path == null)
            return null;

        var baseUrl = _configuration[$"ServiceUrls:{service}"];

        return string.IsNullOrWhiteSpace(baseUrl)
            ? null
            : $"{baseUrl.TrimEnd('/')}/{path}";
    }
}