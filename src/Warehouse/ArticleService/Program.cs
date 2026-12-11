using ArticleService;
using Microsoft.EntityFrameworkCore;
using WarehouseShared;

var builder = WebApplication.CreateBuilder(args);
builder.AddWarehouse("ArticleService");
builder.Services.AddDbContext<ArticleDb>((sp, o) =>
    o.UseSqlite(sp.GetRequiredService<IConfiguration>().GetConnectionString("Db") ?? "Data Source=Articles.sqlite"));
builder.Services.AddHostedService<OrderPickedSubscriber>();

var app = builder.Build();
using (var scope = app.Services.CreateScope())
    scope.ServiceProvider.GetRequiredService<ArticleDb>().Database.EnsureCreated();
app.UseWarehouse();

// ---------- Kategorien ----------
app.MapGet("/categories", async (ArticleDb db) => await db.Categories.OrderBy(c => c.Name).ToListAsync())
   .RequireAuthorization().WithTags("Categories");

app.MapPost("/categories", async (NewCategoryDto dto, ArticleDb db, IEventPublisher mq) =>
{
    if (string.IsNullOrWhiteSpace(dto.Name)) return Results.BadRequest("Name fehlt");
    var c = new Category { Name = dto.Name.Trim(), Description = dto.Description };
    db.Categories.Add(c);
    await db.SaveChangesAsync();
    mq.Publish("ArticleService.Command.NewCategory", new { c.Id, c.Name });
    return Results.Created($"/categories/{c.Id}", c);
}).RequireAuthorization("staff").WithTags("Categories");

// ---------- Artikel (Queries) ----------
app.MapGet("/articles", async (ArticleDb db) =>
{
    var list = await db.Articles.Include(a => a.Category).OrderBy(a => a.Id).ToListAsync();
    return list.Select(ArticleDto.From);
}).RequireAuthorization().WithTags("Articles");

app.MapGet("/articles/{id:int}", async (int id, ArticleDb db) =>
{
    var a = await db.Articles.Include(x => x.Category).FirstOrDefaultAsync(x => x.Id == id);
    return a is null ? Results.NotFound() : Results.Ok(ArticleDto.From(a));
}).RequireAuthorization().WithTags("Articles");

// ---------- Artikel (Commands) ----------
app.MapPost("/articles", async (NewArticleDto dto, ArticleDb db, IEventPublisher mq) =>
{
    if (string.IsNullOrWhiteSpace(dto.Name)) return Results.BadRequest("Name fehlt");
    if (dto.Price < 0) return Results.BadRequest("Preis darf nicht negativ sein");
    if (dto.CategoryId is not null && !await db.Categories.AnyAsync(c => c.Id == dto.CategoryId))
        return Results.BadRequest("Kategorie existiert nicht");

    var a = new Article { Name = dto.Name.Trim(), CategoryId = dto.CategoryId, Price = dto.Price };
    db.Articles.Add(a);
    await db.SaveChangesAsync();
    mq.Publish("ArticleService.Command.NewArticle", new { a.Id, a.Name, a.CategoryId, a.Price });
    return Results.Created($"/articles/{a.Id}", ArticleDto.From(a));
}).RequireAuthorization("staff").WithTags("Articles");

app.MapPut("/articles/{id:int}", async (int id, UpdateArticleDto dto, ArticleDb db, IEventPublisher mq) =>
{
    if (string.IsNullOrWhiteSpace(dto.Name)) return Results.BadRequest("Name fehlt");
    if (dto.Price < 0) return Results.BadRequest("Preis darf nicht negativ sein");
    if (dto.CategoryId is not null && !await db.Categories.AnyAsync(c => c.Id == dto.CategoryId))
        return Results.BadRequest("Kategorie existiert nicht");
    var a = await db.Articles.FirstOrDefaultAsync(x => x.Id == id);
    if (a is null) return Results.NotFound();

    a.Name = dto.Name.Trim();
    a.CategoryId = dto.CategoryId;
    a.Price = dto.Price;
    await db.SaveChangesAsync();
    mq.Publish("ArticleService.Command.UpdateArticle", new { a.Id, a.Name, a.CategoryId, a.Price });
    return Results.Ok(ArticleDto.From(a));
}).RequireAuthorization("staff").WithTags("Articles");

app.MapPost("/articles/{id:int}/goods-receipt", async (int id, GoodsReceiptDto dto, ArticleDb db, IEventPublisher mq) =>
{
    if (dto.Quantity <= 0) return Results.BadRequest("Menge muss grösser als 0 sein");
    var a = await db.Articles.FirstOrDefaultAsync(x => x.Id == id);
    if (a is null) return Results.NotFound();

    a.QuantityInStock += dto.Quantity;
    await db.SaveChangesAsync();
    mq.Publish("ArticleService.Command.GoodsReceipt", new { articleId = a.Id, dto.Quantity, newStock = a.QuantityInStock });
    return Results.Ok(ArticleDto.From(a));
}).RequireAuthorization("staff").WithTags("Articles");

// ---------- Import (nur für das ETL) ----------
app.MapPost("/import", async (ArticleImportDto dto, bool? replace, ArticleDb db, IEventPublisher mq) =>
{
    if ((await db.Articles.AnyAsync() || await db.Categories.AnyAsync()) && replace != true)
        return Results.Conflict("Es sind schon Daten vorhanden. Mit ?replace=true ersetzen.");

    await db.Articles.ExecuteDeleteAsync();
    await db.Categories.ExecuteDeleteAsync();
    db.Categories.AddRange(dto.Categories.Select(c => new Category { Id = c.Id, Name = c.Name, Description = c.Description }));
    await db.SaveChangesAsync();
    db.Articles.AddRange(dto.Articles.Select(a => new Article
    {
        Id = a.Id, Name = a.Name, CategoryId = a.CategoryId, Price = a.Price, QuantityInStock = a.QuantityInStock
    }));
    await db.SaveChangesAsync();

    var result = new { categories = dto.Categories.Count, articles = dto.Articles.Count };
    mq.Publish("ArticleService.Command.Import", result);
    return Results.Ok(result);
}).RequireAuthorization("staff").WithTags("Import");

app.Run();
