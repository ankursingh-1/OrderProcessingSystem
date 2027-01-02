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

    private const int MaxAttempts = 3;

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

        // Recover events interrupted by an EventBus restart.
        await RecoverInterruptedEvents(stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessPendingEvents(stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Dispatcher error.");
            }

            try
            {
                await Task.Delay(2000, stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        _logger.LogInformation("Event Dispatcher stopped.");
    }

    // RECOVER INTERRUPTED EVENTS
    private async Task RecoverInterruptedEvents(
        CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<EventBusDbContext>();

        var interruptedEvents = await db.EventMessages
            .Where(x => x.Status == "Processing")
            .ToListAsync(cancellationToken);

        foreach (var eventMessage in interruptedEvents)
        {
            if (eventMessage.Attempts >= MaxAttempts)
            {
                eventMessage.Status = "DeadLetter";
                eventMessage.NextAttemptAt = null;

                eventMessage.ErrorMessage =
                    "Maximum attempts reached before EventBus restart.";
            }
            else
            {
                eventMessage.Status = "Failed";
                eventMessage.NextAttemptAt = DateTime.UtcNow;

                eventMessage.ErrorMessage =
                    "Event recovered after EventBus restart.";
            }
        }

        if (interruptedEvents.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);

            _logger.LogWarning(
                "Recovered {Count} interrupted events.",
                interruptedEvents.Count);
        }
    }

    // PROCESS PENDING EVENTS
    private async Task ProcessPendingEvents(
        CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<EventBusDbContext>();

        var events = await db.EventMessages
            .Where(x =>
                x.Status == "Pending" ||
                (x.Status == "Failed" &&
                 x.Attempts < MaxAttempts &&
                 (x.NextAttemptAt == null ||
                  x.NextAttemptAt <= DateTime.UtcNow)))
            .OrderBy(x => x.CreatedAt)
            .Take(10)
            .ToListAsync(cancellationToken);

        foreach (var eventMessage in events)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                eventMessage.Status = "Processing";
                eventMessage.Attempts++;

                await db.SaveChangesAsync(cancellationToken);

                var endpoints =
                    GetEndpoints(eventMessage.EventType);

                if (endpoints.Count == 0)
                {
                    throw new InvalidOperationException(
                        $"No endpoints configured for event: {eventMessage.EventType}");
                }

                var payload =
                    JsonSerializer.Deserialize<JsonElement>(
                        eventMessage.Payload);

                var client = _httpClientFactory.CreateClient();

                client.Timeout = TimeSpan.FromSeconds(30);

                foreach (var endpoint in endpoints)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var response = await client.PostAsJsonAsync(
                        endpoint,
                        payload,
                        cancellationToken);

                    var responseBody =
                        await response.Content.ReadAsStringAsync(
                            cancellationToken);

                    if (!response.IsSuccessStatusCode)
                    {
                        throw new HttpRequestException(
                            $"Service: {endpoint} | " +
                            $"Status: {(int)response.StatusCode} | " +
                            $"Response: {responseBody}");
                    }

                    _logger.LogInformation(
                        "Event {EventId} dispatched to {Endpoint}.",
                        eventMessage.Id,
                        endpoint);
                }

                eventMessage.Status = "Processed";
                eventMessage.ProcessedAt = DateTime.UtcNow;
                eventMessage.NextAttemptAt = null;
                eventMessage.ErrorMessage = null;

                _logger.LogInformation(
                    "Event {EventId} ({EventType}) processed successfully.",
                    eventMessage.Id,
                    eventMessage.EventType);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                // Leave Processing status for recovery on next startup.
                throw;
            }
            catch (Exception ex)
            {
                eventMessage.ErrorMessage = ex.Message;

                if (eventMessage.Attempts >= MaxAttempts)
                {
                    eventMessage.Status = "DeadLetter";
                    eventMessage.NextAttemptAt = null;

                    _logger.LogError(
                        ex,
                        "Event {EventId} moved to DeadLetter.",
                        eventMessage.Id);
                }
                else
                {
                    eventMessage.Status = "Failed";

                    var retryDelay = Math.Min(
                        5 * Math.Pow(
                            2,
                            eventMessage.Attempts - 1),
                        60);

                    eventMessage.NextAttemptAt =
                        DateTime.UtcNow.AddSeconds(retryDelay);

                    _logger.LogWarning(
                        ex,
                        "Event {EventId} failed. Retry {Attempt}/{MaxAttempts} scheduled after {Delay} seconds.",
                        eventMessage.Id,
                        eventMessage.Attempts,
                        MaxAttempts,
                        retryDelay);
                }
            }

            await db.SaveChangesAsync(cancellationToken);
        }
    }

    // EVENT ROUTING
    private List<string> GetEndpoints(string eventType)
    {
        var routes = eventType switch
        {
            "OrderCreated" => new[]
            {
                ("InventoryService", "api/events/order-created")
            },

            "InventoryReserved" => new[]
            {
                ("PaymentService", "api/events/inventory-reserved")
            },

            "PaymentAuthorized" => new[]
            {
                ("InventoryService", "api/events/payment-authorized")
            },

            "PaymentFailed" => new[]
{
    ("InventoryService", "api/events/payment-failed"),
    ("OrderService", "api/events/payment-failed")
},

            "InventoryConfirmed" => new[]
            {
                ("ShippingService", "api/events/inventory-confirmed")
            },

            "ShipmentCreated" => new[]
            {
                ("NotificationService", "api/events/shipment-created"),
                ("OrderService", "api/events/shipment-created")
            },

            _ => Array.Empty<(string Service, string Path)>()
        };

        var endpoints = new List<string>();

        foreach (var route in routes)
        {
            var baseUrl =
                _configuration[$"ServiceUrls:{route.Item1}"];

            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                throw new InvalidOperationException(
                    $"Service URL missing: {route.Item1}");
            }

            endpoints.Add(
                $"{baseUrl.TrimEnd('/')}/{route.Item2}");
        }

        return endpoints;
    }
}