using Microsoft.EntityFrameworkCore;

namespace EventLogService;

public class StoredEvent
{
    public int Id { get; set; }
    public DateTime ReceivedAt { get; set; }
    public string RoutingKey { get; set; } = "";
    public string Payload { get; set; } = "";
}

public class EventLogDb(DbContextOptions<EventLogDb> options) : DbContext(options)
{
    public DbSet<StoredEvent> Events => Set<StoredEvent>();
}

public record EventDto(int Id, DateTime ReceivedAt, string RoutingKey, string Payload);
