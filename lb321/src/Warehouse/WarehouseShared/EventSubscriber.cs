using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace WarehouseShared;

/// <summary>
/// Basisklasse für Subscriber (das "Sub" im Pub-Sub). Läuft als Hintergrunddienst,
/// unabhängig von HTTP-Requests. Eigene Queue pro Subscriber, gebunden an die Routing-Keys.
/// </summary>
public abstract class EventSubscriber : BackgroundService
{
    private readonly IConfiguration _cfg;
    protected readonly ILogger Log;

    protected EventSubscriber(IConfiguration cfg, ILogger log)
    {
        _cfg = cfg;
        Log = log;
    }

    protected abstract string QueueName { get; }
    protected abstract string[] RoutingKeys { get; }
    protected abstract Task HandleAsync(string routingKey, string json, CancellationToken ct);

    protected override Task ExecuteAsync(CancellationToken ct) => Task.Run(async () =>
    {
        if (_cfg["RabbitMq:Enabled"] == "false") return;   // für Tests

        var uri = _cfg["RabbitMq:Uri"] ?? throw new InvalidOperationException("RabbitMq:Uri fehlt");
        var exchange = _cfg["RabbitMq:ExchangeName"] ?? "ZuckererEventSource";
        var factory = new ConnectionFactory
        {
            Uri = new Uri(uri),
            DispatchConsumersAsync = true,
            RequestedConnectionTimeout = TimeSpan.FromSeconds(5),
            AutomaticRecoveryEnabled = true
        };

        IConnection? conn = null;
        while (!ct.IsCancellationRequested && conn is null)
        {
            try { conn = factory.CreateConnection(); }
            catch (Exception ex)
            {
                Log.LogWarning("RabbitMQ nicht erreichbar ({Message}), neuer Versuch in 3 s", ex.Message);
                try { await Task.Delay(3000, ct); } catch (OperationCanceledException) { return; }
            }
        }
        if (conn is null) return;

        using var connection = conn;
        using var ch = connection.CreateModel();
        ch.ExchangeDeclare(exchange, ExchangeType.Topic, durable: true);
        ch.QueueDeclare(QueueName, durable: true, exclusive: false, autoDelete: false);
        foreach (var key in RoutingKeys) ch.QueueBind(QueueName, exchange, key);

        var consumer = new AsyncEventingBasicConsumer(ch);
        consumer.Received += async (_, ea) =>
        {
            try
            {
                var json = Encoding.UTF8.GetString(ea.Body.ToArray());
                await HandleAsync(ea.RoutingKey, json, ct);
                ch.BasicAck(ea.DeliveryTag, false);
            }
            catch (Exception ex)
            {
                Log.LogError(ex, "Event {RoutingKey} konnte nicht verarbeitet werden", ea.RoutingKey);
                ch.BasicNack(ea.DeliveryTag, false, false);
            }
        };
        ch.BasicConsume(QueueName, autoAck: false, consumer);
        Log.LogInformation("Subscriber {Queue} läuft ({Keys})", QueueName, string.Join(", ", RoutingKeys));

        try { await Task.Delay(Timeout.Infinite, ct); } catch (OperationCanceledException) { }
    }, ct);
}
