using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using OrderService;
using WarehouseShared;

var builder = WebApplication.CreateBuilder(args);
builder.AddWarehouse("OrderService");
builder.Services.AddDbContext<OrderDb>((sp, o) =>
    o.UseSqlite(sp.GetRequiredService<IConfiguration>().GetConnectionString("Db") ?? "Data Source=Orders.sqlite"));

var app = builder.Build();
using (var scope = app.Services.CreateScope())
    scope.ServiceProvider.GetRequiredService<OrderDb>().Database.EnsureCreated();
app.UseWarehouse();

// ---------- Bestellung aufgeben (Kunde) ----------
app.MapPost("/orders", async (NewOrderDto dto, ClaimsPrincipal user, OrderDb db, IEventPublisher mq) =>
{
    if (dto.Items is null || dto.Items.Count == 0) return Results.BadRequest("Mindestens eine Position nötig");
    if (dto.Items.Any(i => i.Quantity <= 0 || i.ArticleId <= 0)) return Results.BadRequest("Artikel und Menge müssen grösser als 0 sein");

    var order = new Order
    {
        CustomerUsername = user.Identity?.Name,
        Items = dto.Items.Select(i => new OrderItem { ArticleId = i.ArticleId, Quantity = i.Quantity }).ToList()
    };
    db.Orders.Add(order);
    await db.SaveChangesAsync();
    mq.Publish("OrderService.Command.NewOrder", new { orderId = order.Id, customer = order.CustomerUsername, items = dto.Items });
    return Results.Created($"/orders/{order.Id}", OrderDto.From(order));
}).RequireAuthorization("customer").WithTags("Orders");

// ---------- Queries ----------
app.MapGet("/orders", async (ClaimsPrincipal user, OrderDb db) =>
{
    var me = user.Identity?.Name;
    var q = db.Orders.Include(o => o.Items).AsQueryable();
    if (!user.IsInRole("staff")) q = q.Where(o => o.CustomerUsername == me);   // Kunden sehen nur eigene
    return (await q.OrderBy(o => o.Id).ToListAsync()).Select(OrderDto.From);
}).RequireAuthorization().WithTags("Orders");

app.MapGet("/orders/{id:int}", async (int id, ClaimsPrincipal user, OrderDb db) =>
{
    var o = await db.Orders.Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == id);
    if (o is null) return Results.NotFound();
    if (!user.IsInRole("staff") && o.CustomerUsername != user.Identity?.Name) return Results.Forbid();
    return Results.Ok(OrderDto.From(o));
}).RequireAuthorization().WithTags("Orders");

// ---------- Statuswechsel (Mitarbeiter): Open -> Picked -> ReadyToShip -> Shipped ----------
static async Task<IResult> Move(int id, OrderStatus from, OrderStatus to, string eventKey, OrderDb db, IEventPublisher mq)
{
    var o = await db.Orders.Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == id);
    if (o is null) return Results.NotFound();
    if (o.Status != from) return Results.Conflict($"Statuswechsel nicht erlaubt: {o.Status} -> {to} (erwartet wird {from})");

    o.Status = to;
    await db.SaveChangesAsync();
    mq.Publish(eventKey, new
    {
        orderId = o.Id,
        status = to.ToString(),
        items = o.Items.Select(i => new { articleId = i.ArticleId, quantity = i.Quantity }).ToList()
    });
    return Results.Ok(OrderDto.From(o));
}

// Beim Kommissionieren hört der ArticleService mit und bucht den Bestand ab (Pub-Sub)
app.MapPost("/orders/{id:int}/pick", (int id, OrderDb db, IEventPublisher mq) =>
    Move(id, OrderStatus.Open, OrderStatus.Picked, "OrderService.Command.PickOrder", db, mq))
   .RequireAuthorization("staff").WithTags("Orders");

app.MapPost("/orders/{id:int}/ready", (int id, OrderDb db, IEventPublisher mq) =>
    Move(id, OrderStatus.Picked, OrderStatus.ReadyToShip, "OrderService.Command.ReadyToShip", db, mq))
   .RequireAuthorization("staff").WithTags("Orders");

app.MapPost("/orders/{id:int}/ship", (int id, OrderDb db, IEventPublisher mq) =>
    Move(id, OrderStatus.ReadyToShip, OrderStatus.Shipped, "OrderService.Command.ShipOrder", db, mq))
   .RequireAuthorization("staff").WithTags("Orders");

// ---------- Import (nur für das ETL) ----------
app.MapPost("/import", async (OrderImportDto dto, bool? replace, OrderDb db, IEventPublisher mq) =>
{
    if (await db.Orders.AnyAsync() && replace != true)
        return Results.Conflict("Es sind schon Daten vorhanden. Mit ?replace=true ersetzen.");
    foreach (var row in dto.Orders)
        if (!Enum.TryParse<OrderStatus>(row.Status, out _)) return Results.BadRequest($"Unbekannter Status: {row.Status}");

    await db.OrderItems.ExecuteDeleteAsync();
    await db.Orders.ExecuteDeleteAsync();
    db.Orders.AddRange(dto.Orders.Select(r => new Order
    {
        Id = r.Id, ClientId = r.ClientId, CreatedAt = r.CreatedAt, Status = Enum.Parse<OrderStatus>(r.Status),
        Items = r.Items.Select(i => new OrderItem { ArticleId = i.ArticleId, Quantity = i.Quantity }).ToList()
    }));
    await db.SaveChangesAsync();

    var result = new { orders = dto.Orders.Count, items = dto.Orders.Sum(o => o.Items.Count) };
    mq.Publish("OrderService.Command.Import", result);
    return Results.Ok(result);
}).RequireAuthorization("staff").WithTags("Import");

app.Run();
