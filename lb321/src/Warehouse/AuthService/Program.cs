using System.Security.Claims;
using AuthService;
using WarehouseShared;

var builder = WebApplication.CreateBuilder(args);
builder.AddWarehouse("AuthService");

var app = builder.Build();
app.UseWarehouse();

// Login: Benutzername + Passwort gegen die Benutzerdatei prüfen, JWT mit Gruppen zurückgeben
app.MapPost("/login", (LoginDto dto, IConfiguration cfg, IEventPublisher mq, ILoggerFactory lf) =>
{
    if (string.IsNullOrWhiteSpace(dto.Username) || string.IsNullOrEmpty(dto.Password))
        return Results.BadRequest("Benutzername und Passwort angeben");

    var user = UserStore.Find(cfg["AppSettings:UsersFile"] ?? "users.json", dto.Username);
    if (user is null || !UserStore.PasswordMatches(user, dto.Password))
    {
        // gleiche Antwort für "Benutzer unbekannt" und "Passwort falsch"
        lf.CreateLogger("Auth").LogWarning("Login fehlgeschlagen");
        return Results.Unauthorized();
    }

    var minutes = int.Parse(cfg["JwtSettings:Minutes"] ?? "30");
    var (token, expires) = JwtTokens.Create(cfg["JwtSettings:Secret"]!, user.Username, user.Groups, TimeSpan.FromMinutes(minutes));
    mq.Publish("AuthService.Command.Login", new { user.Username });
    return Results.Ok(new TokenDto(token, expires));
}).AllowAnonymous().WithTags("Auth");

// Verlängern: nur mit noch gültigem Token (abgelaufene Token weist die Authentisierung mit 401 ab)
app.MapPost("/refresh", (ClaimsPrincipal user, IConfiguration cfg, IEventPublisher mq) =>
{
    var name = user.Identity?.Name;
    if (string.IsNullOrEmpty(name)) return Results.Unauthorized();

    var groups = user.FindAll("role").Select(c => c.Value).ToList();
    var minutes = int.Parse(cfg["JwtSettings:Minutes"] ?? "30");
    var (token, expires) = JwtTokens.Create(cfg["JwtSettings:Secret"]!, name, groups, TimeSpan.FromMinutes(minutes));
    mq.Publish("AuthService.Command.Refresh", new { Username = name });
    return Results.Ok(new TokenDto(token, expires));
}).RequireAuthorization().WithTags("Auth");

app.Run();
