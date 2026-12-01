using System.Net;

namespace VitreousClean._1.Blazor.Tests;

/// <summary>
/// Requests the pages over HTTP, the way a browser first loads them: the server renders the HTML
/// (prerendering), with routing, the generated dispatcher, the pipeline behaviors, the handlers and
/// the database. What happens after the circuit connects is in <see cref="OrderComponentTests"/>.
/// </summary>
public sealed class OrderPageTests(WebFactory factory) : IClassFixture<WebFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_order_list_is_the_home_page()
    {
        var html = await _client.GetStringAsync("/", Ct);

        Assert.Contains("<h1>Orders</h1>", html);
    }

    [Fact]
    public async Task The_place_page_has_the_form()
    {
        var html = await _client.GetStringAsync("/orders/place", Ct);

        Assert.Contains("<h1>Place an order</h1>", html);
        Assert.Contains("id=\"customer-email\"", html);
    }

    [Fact]
    public async Task An_unknown_order_shows_the_error_page()
    {
        var response = await _client.GetAsync($"/orders/{Guid.NewGuid()}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("was not found", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task An_unknown_address_shows_the_error_page()
    {
        var response = await _client.GetAsync("/nowhere/to/be/found", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("There is no page at this address.", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task A_form_post_without_the_antiforgery_token_is_rejected()
    {
        var response = await _client.PostAsync("/orders/place", new FormUrlEncodedContent(new Dictionary<string, string> { ["CustomerEmail"] = "ada@example.com" }), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
