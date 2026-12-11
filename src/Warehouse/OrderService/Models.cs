using Microsoft.EntityFrameworkCore;

namespace OrderService;

public enum OrderStatus { Open, Picked, ReadyToShip, Shipped }

public class Order
{
    public int Id { get; set; }
    public string? CustomerUsername { get; set; }   // neue Bestellungen
    public int? ClientId { get; set; }              // importierte Bestellungen (ID im ClientService)
    public OrderStatus Status { get; set; } = OrderStatus.Open;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<OrderItem> Items { get; set; } = [];
}

public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int ArticleId { get; set; }
    public int Quantity { get; set; }
}

public class OrderDb(DbContextOptions<OrderDb> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    protected override void OnModelCreating(ModelBuilder b) =>
        b.Entity<Order>().Property(o => o.Status).HasConversion<string>();
}

public record ItemDto(int ArticleId, int Quantity);
public record NewOrderDto(List<ItemDto> Items);
public record OrderDto(int Id, string? CustomerUsername, int? ClientId, string Status, DateTime CreatedAt, List<ItemDto> Items)
{
    public static OrderDto From(Order o) =>
        new(o.Id, o.CustomerUsername, o.ClientId, o.Status.ToString(), o.CreatedAt,
            o.Items.Select(i => new ItemDto(i.ArticleId, i.Quantity)).ToList());
}

public record OrderRow(int Id, int? ClientId, DateTime CreatedAt, string Status, List<ItemDto> Items);
public record OrderImportDto(List<OrderRow> Orders);
