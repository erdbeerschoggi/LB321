using System.Net;
using System.Net.Http.Json;
using ArticleService;
using Xunit;

namespace ServiceTests;

public class ArticleApiTests : IClassFixture<ApiFactory<ArticleDb>>
{
    private readonly ApiFactory<ArticleDb> _f;
    public ArticleApiTests(ApiFactory<ArticleDb> f) => _f = f;

    [Fact]
    public async Task GetArticles_WithoutToken_Returns401()
    {
        var r = await _f.CreateClient().GetAsync("/articles");
        Assert.Equal(HttpStatusCode.Unauthorized, r.StatusCode);
    }

    [Fact]
    public async Task PostArticle_AsCustomer_Returns403()
    {
        var c = _f.CreateClient().As("kunde", "customer");
        var r = await c.PostAsJsonAsync("/articles", new { name = "Praline", price = 2.5 });
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }

    [Fact]
    public async Task PostArticle_AsStaff_Returns201_AndPublishesEvent()
    {
        var c = _f.CreateClient().As("mitarbeiter", "staff");
        var r = await c.PostAsJsonAsync("/articles", new { name = "Praline Haselnuss", price = 2.5 });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.Contains("ArticleService.Command.NewArticle", _f.Publisher.Keys);
    }

    [Fact]
    public async Task PostArticle_EmptyName_Returns400()
    {
        var c = _f.CreateClient().As("mitarbeiter", "staff");
        var r = await c.PostAsJsonAsync("/articles", new { name = "", price = 1 });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task GoodsReceipt_IncreasesStock()
    {
        var c = _f.CreateClient().As("mitarbeiter", "staff");
        var created = await (await c.PostAsJsonAsync("/articles", new { name = "Trüffel", price = 3 }))
            .Content.ReadFromJsonAsync<ArticleDto>();

        var r = await c.PostAsJsonAsync($"/articles/{created!.Id}/goods-receipt", new { quantity = 5 });

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var updated = await r.Content.ReadFromJsonAsync<ArticleDto>();
        Assert.Equal(5, updated!.QuantityInStock);
    }

    [Fact]
    public async Task GoodsReceipt_NegativeQuantity_Returns400()
    {
        var c = _f.CreateClient().As("mitarbeiter", "staff");
        var created = await (await c.PostAsJsonAsync("/articles", new { name = "Keks", price = 1 }))
            .Content.ReadFromJsonAsync<ArticleDto>();

        var r = await c.PostAsJsonAsync($"/articles/{created!.Id}/goods-receipt", new { quantity = -1 });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Health_WithoutToken_Returns200()
    {
        var r = await _f.CreateClient().GetAsync("/health");
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
    }
}
