using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;

namespace WarehouseShared;

/// <summary>
/// Publisher für RabbitMQ (Pub-Sub). Verbindet sich erst beim ersten Publish und
/// verbindet sich bei Bedarf neu. Fehler werden geloggt, damit ein Ausfall der Queue
/// die Fachfunktion nicht abstürzen lässt (Folge: Event fehlt im EventLog, siehe docs/05).
/// </summary>
public sealed class MqSender : IEventPublisher, IDisposable
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly ConnectionFactory _factory;
    private readonly string _exchange;
    private readonly string _source;
    private readonly ILogger _log;
    private readonly object _lock = new();
    private IConnection? _conn;
    private IModel? _ch;

    public MqSender(IConfiguration cfg, ILogger log, string serviceName)
    {
        var uri = cfg["RabbitMq:Uri"] ?? throw new InvalidOperationException("RabbitMq:Uri fehlt");
        _exchange = cfg["RabbitMq:ExchangeName"] ?? "ZuckererEventSource";
        _source = serviceName;
        _log = log;
        _factory = new ConnectionFactory
        {
            Uri = new Uri(uri),
            RequestedConnectionTimeout = TimeSpan.FromSeconds(5),
            AutomaticRecoveryEnabled = true
        };
    }

    private void EnsureConnected()
    {
        if (_ch is { IsOpen: true }) return;
        _ch?.Dispose();
        _conn?.Dispose();
        _conn = _factory.CreateConnection();
        _ch = _conn.CreateModel();
        _ch.ExchangeDeclare(_exchange, ExchangeType.Topic, durable: true);
    }

    public void Publish(string routingKey, object data)
    {
        // Einheitliches Event-Format (Envelope), damit der EventLogService alles gleich speichern kann
        var envelope = new { eventType = routingKey, timestamp = DateTime.UtcNow, source = _source, data };
        var body = JsonSerializer.SerializeToUtf8Bytes(envelope, Json);
        try
        {
            lock (_lock)
            {
                EnsureConnected();
                var props = _ch!.CreateBasicProperties();
                props.Persistent = true;
                props.ContentType = "application/json";
                _ch.BasicPublish(_exchange, routingKey, props, body);
            }
            _log.LogInformation("Event publiziert: {RoutingKey}", routingKey);
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Event {RoutingKey} konnte NICHT publiziert werden (RabbitMQ erreichbar?)", routingKey);
        }
    }

    public void Dispose()
    {
        _ch?.Dispose();
        _conn?.Dispose();
    }
}
