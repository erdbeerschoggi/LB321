using System.Security.Claims;
using ClientService;
using Microsoft.EntityFrameworkCore;
using WarehouseShared;

var builder = WebApplication.CreateBuilder(args);
builder.AddWarehouse("ClientService");
builder.Services.AddDbContext<ClientDb>((sp, o) =>
    o.UseSqlite(sp.GetRequiredService<IConfiguration>().GetConnectionString("Db") ?? "Data Source=Clients.sqlite"));

var app = builder.Build();
using (var scope = app.Services.CreateScope())
    scope.ServiceProvider.GetRequiredService<ClientDb>().Database.EnsureCreated();
app.UseWarehouse();

static bool Valid(string first, string last, string email) =>
    !string.IsNullOrWhiteSpace(first) && !string.IsNullOrWhiteSpace(last) &&
    !string.IsNullOrWhiteSpace(email) && email.Contains('@');

// Registrieren: legt das Kundenprofil für den angemeldeten Benutzer an
app.MapPost("/clients", async (NewClientDto dto, ClaimsPrincipal user, ClientDb db, IEventPublisher mq) =>
{
    var username = user.Identity?.Name;
    if (string.IsNullOrEmpty(username)) return Results.Unauthorized();
    if (!Valid(dto.FirstName, dto.LastName, dto.Email)) return Results.BadRequest("Vorname, Nachname und gültige E-Mail angeben");
    if (await db.Clients.AnyAsync(c => c.Username == username)) return Results.Conflict("Profil existiert bereits");

    var c = new Client
    {
        Username = username, FirstName = dto.FirstName.Trim(), LastName = dto.LastName.Trim(),
        Email = dto.Email.Trim(), Phone = dto.Phone
    };
    db.Clients.Add(c);
    await db.SaveChangesAsync();
    // bewusst nur IDs im Event: keine Personendaten im EventLog (Datenschutz)
    mq.Publish("ClientService.Command.NewClient", new { c.Id, c.Username });
    return Results.Created("/clients/me", ClientDto.From(c));
}).RequireAuthorization().WithTags("Clients");

app.MapGet("/clients/me", async (ClaimsPrincipal user, ClientDb db) =>
{
    var username = user.Identity?.Name;
    var c = await db.Clients.FirstOrDefaultAsync(x => x.Username == username);
    return c is null ? Results.NotFound() : Results.Ok(ClientDto.From(c));
}).RequireAuthorization().WithTags("Clients");

app.MapPut("/clients/me", async (UpdateClientDto dto, ClaimsPrincipal user, ClientDb db, IEventPublisher mq) =>
{
    if (!Valid(dto.FirstName, dto.LastName, dto.Email)) return Results.BadRequest("Vorname, Nachname und gültige E-Mail angeben");
    var username = user.Identity?.Name;
    var c = await db.Clients.FirstOrDefaultAsync(x => x.Username == username);
    if (c is null) return Results.NotFound();

    c.FirstName = dto.FirstName.Trim(); c.LastName = dto.LastName.Trim(); c.Email = dto.Email.Trim(); c.Phone = dto.Phone;
    await db.SaveChangesAsync();
    mq.Publish("ClientService.Command.UpdateClient", new { c.Id });
    return Results.Ok(ClientDto.From(c));
}).RequireAuthorization().WithTags("Clients");

app.MapDelete("/clients/me", async (ClaimsPrincipal user, ClientDb db, IEventPublisher mq) =>
{
    var username = user.Identity?.Name;
    var c = await db.Clients.FirstOrDefaultAsync(x => x.Username == username);
    if (c is null) return Results.NotFound();

    db.Clients.Remove(c);
    await db.SaveChangesAsync();
    mq.Publish("ClientService.Command.DeleteClient", new { c.Id });
    return Results.NoContent();
}).RequireAuthorization().WithTags("Clients");

app.MapGet("/clients", async (ClientDb db) =>
    (await db.Clients.OrderBy(c => c.Id).ToListAsync()).Select(ClientDto.From))
   .RequireAuthorization("staff").WithTags("Clients");

app.MapPost("/import", async (ClientImportDto dto, bool? replace, ClientDb db, IEventPublisher mq) =>
{
    if (await db.Clients.AnyAsync() && replace != true)
        return Results.Conflict("Es sind schon Daten vorhanden. Mit ?replace=true ersetzen.");

    await db.Clients.ExecuteDeleteAsync();
    db.Clients.AddRange(dto.Clients.Select(c => new Client
    {
        Id = c.Id, FirstName = c.FirstName, LastName = c.LastName ?? "", Email = c.Email ?? "", Phone = c.Phone
    }));
    await db.SaveChangesAsync();

    var result = new { clients = dto.Clients.Count };
    mq.Publish("ClientService.Command.Import", result);
    return Results.Ok(result);
}).RequireAuthorization("staff").WithTags("Import");

app.Run();
