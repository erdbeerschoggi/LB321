using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WarehouseShared;

namespace ArticleService;

/// <summary>
/// Hört auf "OrderService.Command.PickOrder" und bucht den Bestand ab.
/// Das behebt den Fehler des Altsystems (dort wurde der Lagerbestand nie reduziert).
/// </summary>
public class OrderPickedSubscriber(IConfiguration cfg, ILogger<OrderPickedSubscriber> logger, IServiceScopeFactory scopes)
    : EventSubscriber(cfg, logger)
{
    protected override string QueueName => "ArticleService.OrderPicked";
    protected override string[] RoutingKeys => ["OrderService.Command.PickOrder"];

    protected override async Task HandleAsync(string routingKey, string json, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(json);
        var data = doc.RootElement.GetProperty("data");
        var items = data.GetProperty("items");

        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ArticleDb>();

        foreach (var item in items.EnumerateArray())
        {
            var articleId = item.GetProperty("articleId").GetInt32();
            var quantity = item.GetProperty("quantity").GetInt32();
            var article = await db.Articles.FirstOrDefaultAsync(a => a.Id == articleId, ct);
            if (article is null)
            {
                Log.LogWarning("Artikel {ArticleId} aus Bestellung nicht gefunden", articleId);
                continue;
            }
            if (article.QuantityInStock < quantity)
                Log.LogWarning("Bestand von Artikel {ArticleId} zu klein ({Stock} < {Qty})", articleId, article.QuantityInStock, quantity);
            article.QuantityInStock = Math.Max(0, article.QuantityInStock - quantity);
        }
        await db.SaveChangesAsync(ct);
    }
}
