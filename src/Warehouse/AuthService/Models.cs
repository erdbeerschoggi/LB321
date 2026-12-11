using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AuthService;

public record LoginDto(string Username, string Password);
public record TokenDto(string Token, DateTime ExpiresAt);
public record UserEntry(string Username, string Password, List<string> Groups);

/// <summary>"Externe Benutzerverwaltung": eine Datei (users.json), die von aussen editiert wird.</summary>
public static class UserStore
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static UserEntry? Find(string file, string username)
    {
        if (!File.Exists(file)) return null;
        var users = JsonSerializer.Deserialize<List<UserEntry>>(File.ReadAllText(file), Options) ?? [];
        return users.FirstOrDefault(u => string.Equals(u.Username, username, StringComparison.OrdinalIgnoreCase));
    }

    public static bool PasswordMatches(UserEntry user, string password) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(user.Password), Encoding.UTF8.GetBytes(password));
}
