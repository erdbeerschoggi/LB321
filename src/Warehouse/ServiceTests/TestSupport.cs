using System.Net.Http.Headers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WarehouseShared;

namespace ServiceTests;

/// <summary>Ersetzt RabbitMQ in den Tests: merkt sich nur, welche Events publiziert wurden.</summary>
public class FakePublisher : IEventPublisher
{
    public List<string> Keys { get; } = new();
    public void Publish(string routingKey, object data) { lock (Keys) Keys.Add(routingKey); }
}

public static class TestAuth
{
    public const string Secret = "unit-test-secret-unit-test-secret-1234567890";

    public static HttpClient As(this HttpClient client, string user, params string[] roles)
    {
        var (token, _) = JwtTokens.Create(Secret, user, roles, TimeSpan.FromMinutes(5));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}

/// <summary>Startet einen Service im Speicher, mit eigener SQLite-Datei und ohne RabbitMQ.</summary>
public class ApiFactory<T> : WebApplicationFactory<T> where T : class
{
    public FakePublisher Publisher { get; } = new();
    public Dictionary<string, string?> Extra { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var db = Path.Combine(Path.GetTempPath(), $"test-{Guid.NewGuid():N}.sqlite");
        var settings = new Dictionary<string, string?>
        {
            ["JwtSettings:Secret"] = TestAuth.Secret,
            ["RabbitMq:Enabled"] = "false",
            ["ConnectionStrings:Db"] = $"Data Source={db}"
        };
        foreach (var kv in Extra) settings[kv.Key] = kv.Value;

        builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(settings));
        builder.ConfigureServices(s =>
        {
            s.RemoveAll<IEventPublisher>();
            s.AddSingleton<IEventPublisher>(Publisher);
        });
    }
}
