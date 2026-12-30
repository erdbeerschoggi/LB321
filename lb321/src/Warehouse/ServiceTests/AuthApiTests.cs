using System.Net;
using System.Net.Http.Json;
using AuthService;
using Xunit;

namespace ServiceTests;

public class AuthApiTests : IClassFixture<ApiFactory<LoginDto>>
{
    private readonly ApiFactory<LoginDto> _f;

    public AuthApiTests(ApiFactory<LoginDto> f)
    {
        var users = Path.Combine(Path.GetTempPath(), $"users-{Guid.NewGuid():N}.json");
        File.WriteAllText(users, """[{ "username": "mitarbeiter", "password": "geheim", "groups": ["staff"] }]""");
        f.Extra["AppSettings:UsersFile"] = users;
        _f = f;
    }

    [Fact]
    public async Task Login_WithValidCredentials_ReturnsToken()
    {
        var r = await _f.CreateClient().PostAsJsonAsync("/login", new { username = "mitarbeiter", password = "geheim" });
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var dto = await r.Content.ReadFromJsonAsync<TokenDto>();
        Assert.False(string.IsNullOrEmpty(dto!.Token));
    }

    [Fact]
    public async Task Login_WithWrongPassword_Returns401()
    {
        var r = await _f.CreateClient().PostAsJsonAsync("/login", new { username = "mitarbeiter", password = "falsch" });
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }

    [Fact]
    public async Task Refresh_WithoutToken_Returns401()
    {
        var r = await _f.CreateClient().PostAsync("/refresh", null);
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }
}
