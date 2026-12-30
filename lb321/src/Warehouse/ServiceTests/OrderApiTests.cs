using System.Net;
using System.Net.Http.Json;
using OrderService;
using Xunit;

namespace ServiceTests;

public class OrderApiTests : IClassFixture<ApiFactory<OrderDb>>
{
    private readonly ApiFactory<OrderDb> _f;
    public OrderApiTests(ApiFactory<OrderDb> f) => _f = f;

    private async Task<int> CreateOrder()
    {
        var customer = _f.CreateClient().As("kunde", "customer");
        var r = await customer.PostAsJsonAsync("/orders", new { items = new[] { new { articleId = 1, quantity = 2 } } });
        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        return (await r.Content.ReadFromJsonAsync<OrderDto>())!.Id;
    }

    [Fact]
    public async Task CreateOrder_WithoutItems_Returns400()
    {
        var customer = _f.CreateClient().As("kunde", "customer");
        var r = await customer.PostAsJsonAsync("/orders", new { items = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Ship_DirectlyFromOpen_Returns409()
    {
        var id = await CreateOrder();
        var staff = _f.CreateClient().As("mitarbeiter", "staff");
        var r = await staff.PostAsync($"/orders/{id}/ship", null);
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
    }

    [Fact]
    public async Task FullFlow_Open_Picked_ReadyToShip_Shipped()
    {
        var id = await CreateOrder();
        var staff = _f.CreateClient().As("mitarbeiter", "staff");

        Assert.Equal(HttpStatusCode.OK, (await staff.PostAsync($"/orders/{id}/pick", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await staff.PostAsync($"/orders/{id}/ready", null)).StatusCode);
        var shipped = await staff.PostAsync($"/orders/{id}/ship", null);
        Assert.Equal(HttpStatusCode.OK, shipped.StatusCode);
        Assert.Equal("Shipped", (await shipped.Content.ReadFromJsonAsync<OrderDto>())!.Status);
        Assert.Contains("OrderService.Command.PickOrder", _f.Publisher.Keys);
    }

    [Fact]
    public async Task Customer_CannotPickOrder_Returns403()
    {
        var id = await CreateOrder();
        var customer = _f.CreateClient().As("kunde", "customer");
        var r = await customer.PostAsync($"/orders/{id}/pick", null);
        Assert.Equal(HttpStatusCode.Forbidden, r.StatusCode);
    }
}
