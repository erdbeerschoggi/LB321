using WarehouseShared;

namespace EventLogService;

/// <summary>Event-Sourcing: speichert JEDES Event (Routing-Key "#") unverändert und nur anfügend.</summary>
public class EventLogSubscriber(IConfiguration cfg, ILogger<EventLogSubscriber> logger, IServiceScopeFactory scopes)
    : EventSubscriber(cfg, logger)
{
    protected override string QueueName => "EventLogService.AllEvents";
    protected override string[] RoutingKeys => ["#"];

    protected override async Task HandleAsync(string routingKey, string json, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EventLogDb>();
        db.Events.Add(new StoredEvent { ReceivedAt = DateTime.UtcNow, RoutingKey = routingKey, Payload = json });
        await db.SaveChangesAsync(ct);
    }
}
