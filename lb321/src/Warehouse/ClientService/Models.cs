using Microsoft.EntityFrameworkCore;

namespace ClientService;

public class Client
{
    public int Id { get; set; }
    /// <summary>Login-Name aus dem AuthService (leer bei Kunden aus dem Altsystem).</summary>
    public string? Username { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";
    public string? Phone { get; set; }
}

public class ClientDb(DbContextOptions<ClientDb> options) : DbContext(options)
{
    public DbSet<Client> Clients => Set<Client>();

    protected override void OnModelCreating(ModelBuilder b) =>
        b.Entity<Client>().HasIndex(c => c.Username).IsUnique();   // mehrere NULL sind erlaubt
}

public record NewClientDto(string FirstName, string LastName, string Email, string? Phone);
public record UpdateClientDto(string FirstName, string LastName, string Email, string? Phone);
public record ClientDto(int Id, string? Username, string FirstName, string LastName, string Email, string? Phone)
{
    public static ClientDto From(Client c) => new(c.Id, c.Username, c.FirstName, c.LastName, c.Email, c.Phone);
}

public record ClientRow(int Id, string FirstName, string? LastName, string? Email, string? Phone);
public record ClientImportDto(List<ClientRow> Clients);
