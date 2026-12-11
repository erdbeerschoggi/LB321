using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using MySqlConnector;

// ETL Altsystem (MariaDB) -> neue Services. Variante 1: ein vollständiger Export.
//   E (Extract):   Daten aus der MariaDB lesen
//   T (Transform): Stock summieren, Status umbenennen, Preise in decimal
//   L (Load):      JSON-Datei schreiben und über das API-Gateway in die Services importieren
// Einstellungen per Umgebungsvariablen (Standardwerte unten).
var mysql    = Env("ETL_MYSQL", "Server=localhost;Port=3306;User ID=warehouse_admin;Password=whadmin;Database=M321");
var gateway  = Env("ETL_GATEWAY", "http://localhost:8000").TrimEnd('/');
var user     = Env("ETL_USER", "mitarbeiter");
var password = Env("ETL_PASSWORD", "CHANGE-ME-1");
var outFile  = Env("ETL_OUT", "export.json");

Console.WriteLine("=== EXTRACT ===");
var categories = new List<CategoryRow>();
var articles   = new List<ArticleRow>();
var clients    = new List<ClientRow>();
var orders     = new Dictionary<int, OrderRow>();
var skipped    = 0;

await using (var conn = new MySqlConnection(mysql))
{
    await conn.OpenAsync();

    foreach (var r in await Query(conn, "SELECT CategoryID, Name, Description FROM Categories"))
        categories.Add(new(Convert.ToInt32(r[0]), Convert.ToString(r[1]) ?? "", r[2] as string));

    // Lagerbestand im Altsystem: pro Warenhaus. Neu: eine Summe pro Artikel.
    foreach (var r in await Query(conn,
        "SELECT a.ArticleID, a.Name, a.CategoryID, a.Price, " +
        "COALESCE((SELECT SUM(s.Stock) FROM Stock s WHERE s.ArticleID = a.ArticleID), 0) FROM Articles a"))
        articles.Add(new(Convert.ToInt32(r[0]), Convert.ToString(r[1]) ?? "",
                         r[2] is null ? null : Convert.ToInt32(r[2]),
                         Convert.ToDecimal(r[3]), Convert.ToInt32(r[4])));

    foreach (var r in await Query(conn, "SELECT ClientID, Firstname, Lastname, Email, Phone FROM Clients"))
        clients.Add(new(Convert.ToInt32(r[0]), Convert.ToString(r[1]) ?? "", r[2] as string, r[3] as string, r[4] as string));

    foreach (var r in await Query(conn,
        "SELECT o.OrderID, o.ClientID, o.OrderDate, s.Status FROM Orders o LEFT JOIN OrderStatuses s ON s.StatusID = o.Status"))
    {
        var id = Convert.ToInt32(r[0]);
        orders[id] = new(id, r[1] is null ? null : Convert.ToInt32(r[1]), Convert.ToDateTime(r[2]),
                         MapStatus(Convert.ToString(r[3])), new List<ItemRow>());
    }

    foreach (var r in await Query(conn, "SELECT OrderID, ArticleID, Quantity FROM OrderDetails"))
    {
        if (r[0] is null || r[1] is null || !orders.TryGetValue(Convert.ToInt32(r[0]), out var o)) { skipped++; continue; }
        o.Items.Add(new(Convert.ToInt32(r[1]), Convert.ToInt32(r[2])));
    }
}

var export = new Export(categories, articles, clients, orders.Values.ToList());
await File.WriteAllTextAsync(outFile, JsonSerializer.Serialize(export, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }));
Console.WriteLine($"Export geschrieben: {Path.GetFullPath(outFile)}");
Console.WriteLine($"Altsystem: Kategorien={categories.Count}, Artikel={articles.Count}, Kunden={clients.Count}, " +
                  $"Bestellungen={export.Orders.Count}, Bestellpositionen={export.Orders.Sum(o => o.Items.Count)} (übersprungen: {skipped})");

Console.WriteLine("=== LOAD ===");
using var http = new HttpClient();
var login = await http.PostAsJsonAsync($"{gateway}/api/AuthService/login", new { username = user, password });
login.EnsureSuccessStatusCode();
var token = (await login.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("token").GetString();
http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

await Import("ArticleService", new { categories, articles });
await Import("ClientService", new { clients });
await Import("OrderService", new { orders = export.Orders });
Console.WriteLine("ETL fertig. Vergleiche jetzt die Zahlen (Zählkontrolle, siehe docs/02_Migration.md).");

async Task Import(string service, object body)
{
    var resp = await http.PostAsJsonAsync($"{gateway}/api/{service}/import?replace=true", body);
    Console.WriteLine($"{service}: {(int)resp.StatusCode} {await resp.Content.ReadAsStringAsync()}");
    resp.EnsureSuccessStatusCode();
}

static string Env(string name, string fallback) => Environment.GetEnvironmentVariable(name) ?? fallback;

static string MapStatus(string? old) => (old ?? "").Trim().ToLowerInvariant() switch
{
    "open" or "paid" => "Open",
    "prepared"       => "ReadyToShip",
    "processed"      => "Shipped",
    _ => throw new InvalidOperationException($"Unbekannter Status im Altsystem: '{old}'")
};

static async Task<List<object?[]>> Query(MySqlConnection conn, string sql)
{
    var rows = new List<object?[]>();
    await using var cmd = new MySqlCommand(sql, conn);
    await using var reader = await cmd.ExecuteReaderAsync();
    while (await reader.ReadAsync())
    {
        var row = new object?[reader.FieldCount];
        for (var i = 0; i < row.Length; i++) row[i] = reader.IsDBNull(i) ? null : reader.GetValue(i);
        rows.Add(row);
    }
    return rows;
}

record CategoryRow(int Id, string Name, string? Description);
record ArticleRow(int Id, string Name, int? CategoryId, decimal Price, int QuantityInStock);
record ClientRow(int Id, string FirstName, string? LastName, string? Email, string? Phone);
record ItemRow(int ArticleId, int Quantity);
record OrderRow(int Id, int? ClientId, DateTime CreatedAt, string Status, List<ItemRow> Items);
record Export(List<CategoryRow> Categories, List<ArticleRow> Articles, List<ClientRow> Clients, List<OrderRow> Orders);
