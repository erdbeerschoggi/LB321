using Microsoft.EntityFrameworkCore;

namespace ArticleService;

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
}

public class Article
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int? CategoryId { get; set; }
    public Category? Category { get; set; }
    public decimal Price { get; set; }
    public int QuantityInStock { get; set; }
}

public class ArticleDb(DbContextOptions<ArticleDb> options) : DbContext(options)
{
    public DbSet<Article> Articles => Set<Article>();
    public DbSet<Category> Categories => Set<Category>();
}

// ---- DTOs (Commands) ----
public record NewCategoryDto(string Name, string? Description);
public record NewArticleDto(string Name, int? CategoryId, decimal Price);
public record UpdateArticleDto(string Name, int? CategoryId, decimal Price);
public record GoodsReceiptDto(int Quantity);

// ---- DTOs (Queries) ----
public record ArticleDto(int Id, string Name, int? CategoryId, string? CategoryName, decimal Price, int QuantityInStock)
{
    public static ArticleDto From(Article a) =>
        new(a.Id, a.Name, a.CategoryId, a.Category?.Name, a.Price, a.QuantityInStock);
}

// ---- Import für das ETL (IDs aus dem Altsystem bleiben erhalten) ----
public record CategoryRow(int Id, string Name, string? Description);
public record ArticleRow(int Id, string Name, int? CategoryId, decimal Price, int QuantityInStock);
public record ArticleImportDto(List<CategoryRow> Categories, List<ArticleRow> Articles);
