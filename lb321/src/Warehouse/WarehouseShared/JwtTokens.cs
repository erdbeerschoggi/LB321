using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace WarehouseShared;

/// <summary>Erstellt JWTs. Claims: "name" = Benutzername, "role" = je eine Gruppe.</summary>
public static class JwtTokens
{
    public static SymmetricSecurityKey Key(string secret) => new(Encoding.UTF8.GetBytes(secret));

    public static (string Token, DateTime ExpiresAt) Create(
        string secret, string username, IEnumerable<string> groups, TimeSpan lifetime)
    {
        var claims = new List<Claim> { new("name", username) };
        claims.AddRange(groups.Select(g => new Claim("role", g)));

        var now = DateTime.UtcNow;
        var expires = now.Add(lifetime);
        var token = new JwtSecurityToken(
            claims: claims,
            notBefore: now,
            expires: expires,
            signingCredentials: new SigningCredentials(Key(secret), SecurityAlgorithms.HmacSha256));

        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
