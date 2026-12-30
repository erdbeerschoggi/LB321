using EventLogService;
using Microsoft.EntityFrameworkCore;
using WarehouseShared;

var builder = WebApplication.CreateBuilder(args);
builder.AddWarehouse("EventLogService");
builder.Services.AddDbContext<EventLogDb>((sp, o) =>
    o.UseSqlite(sp.GetRequiredService<IConfiguration>().GetConnectionString("Db") ?? "Data Source=EventLog.sqlite"));
builder.Services.AddHostedService<EventLogSubscriber>();   // läuft dauerhaft im Hintergrund

var app = builder.Build();
using (var scope = app.Services.CreateScope())
    scope.ServiceProvider.GetRequiredService<EventLogDb>().Database.EnsureCreated();
app.UseWarehouse();

// Alle Endpunkte nur für Mitarbeiter (der Service ist zusätzlich nicht im Gateway)
app.MapGet("/events", async (string? type, DateTime? since, DateTime? until, int? limit, EventLogDb db) =>
{
    var q = db.Events.AsQueryable();
    if (!string.IsNullOrWhiteSpace(type)) q = q.Where(e => e.RoutingKey.StartsWith(type));
    if (since is not null) q = q.Where(e => e.ReceivedAt >= since);
    if (until is not null) q = q.Where(e => e.ReceivedAt <= until);
    var list = await q.OrderBy(e => e.Id).Take(Math.Clamp(limit ?? 100, 1, 1000)).ToListAsync();
    return list.Select(e => new EventDto(e.Id, e.ReceivedAt, e.RoutingKey, e.Payload));
}).RequireAuthorization("staff").WithTags("Events");

app.MapGet("/events/count", async (string? type, EventLogDb db) =>
{
    var q = db.Events.AsQueryable();
    if (!string.IsNullOrWhiteSpace(type)) q = q.Where(e => e.RoutingKey.StartsWith(type));
    return Results.Ok(new { count = await q.CountAsync() });
}).RequireAuthorization("staff").WithTags("Events");

app.Run();
