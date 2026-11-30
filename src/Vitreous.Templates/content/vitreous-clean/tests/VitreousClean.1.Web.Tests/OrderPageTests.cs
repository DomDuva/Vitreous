using System.Net;

namespace VitreousClean._1.Web.Tests;

/// <summary>
/// Uses the app the way a browser does: routing, the pages, the generated dispatcher, the
/// pipeline behaviors, the handlers, the database and the views.
/// </summary>
public sealed class OrderPageTests(WebFactory factory) : IClassFixture<WebFactory>
{
    // Follows redirects and keeps cookies, like a browser.
    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_order_list_is_the_home_page()
    {
        var html = await _client.GetStringAsync("/", Ct);

        Assert.Contains("<h1>Orders</h1>", html);
    }

    [Fact]
    public async Task A_placed_order_is_shown_after_the_redirect()
    {
        var response = await PlaceOrder(quantity: 2, unitPrice: 49.90m);

        var html = await response.Content.ReadAsStringAsync(Ct);
        Assert.StartsWith("/Orders/Details/", response.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("Keyboard", html);
        Assert.Contains($"{99.80m:0.00} EUR", html); // in the culture of the request, like the page
    }

    [Fact]
    public async Task An_order_with_invalid_input_goes_back_to_the_form_with_the_errors()
    {
        var response = await PlaceOrder(quantity: 0, unitPrice: 49.90m);

        var html = await response.Content.ReadAsStringAsync(Ct);
        Assert.Equal("/Orders/Place", response.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("validation-summary-errors", html);
    }

    [Fact]
    public async Task An_order_that_breaks_a_business_rule_goes_back_to_the_form()
    {
        // Passes the validator: that a price has at most two decimals is a rule of the domain.
        var response = await PlaceOrder(quantity: 1, unitPrice: 0.001m);

        var html = await response.Content.ReadAsStringAsync(Ct);
        Assert.Equal("/Orders/Place", response.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("at most two decimals", html);
    }

    [Fact]
    public async Task A_form_post_without_the_antiforgery_token_is_rejected()
    {
        var response = await _client.PostAsync("/Orders/Place", new FormUrlEncodedContent(new Dictionary<string, string> { ["Input.CustomerEmail"] = "ada@example.com" }), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_unknown_order_shows_the_error_page()
    {
        var response = await _client.GetAsync($"/Orders/Details/{Guid.NewGuid()}", Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("was not found", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task An_order_ships_once()
    {
        var details = (await PlaceOrder(quantity: 1, unitPrice: 10m)).RequestMessage!.RequestUri!.AbsolutePath;
        var ship    = $"{details}?handler=Ship";

        var first  = await _client.PostFormAsync(details, ship, new Dictionary<string, string>(), Ct);

        // A second tab still showing the button: the token comes from any page with a form.
        var second = await _client.PostFormAsync("/Orders/Place", ship, new Dictionary<string, string>(), Ct);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Contains("""<span class="badge done">Shipped</span>""", await first.Content.ReadAsStringAsync(Ct));
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Contains("was shipped already", await second.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Orders_are_listed_by_status()
    {
        var placed = (await PlaceOrder(quantity: 1, unitPrice: 10m)).RequestMessage!.RequestUri!.AbsolutePath;

        var html = await _client.GetStringAsync("/?status=Shipped", Ct);

        Assert.DoesNotContain(placed, html);
    }

    // The form posts numbers in the culture of the request, as a browser would.
    private Task<HttpResponseMessage> PlaceOrder(int quantity, decimal unitPrice) =>
        _client.PostFormAsync("/Orders/Place", "/Orders/Place", new Dictionary<string, string>
        {
            ["Input.CustomerEmail"]      = "ada@example.com",
            ["Input.Currency"]           = "EUR",
            ["Input.Lines[0].Product"]   = "Keyboard",
            ["Input.Lines[0].Quantity"]  = quantity.ToString(),
            ["Input.Lines[0].UnitPrice"] = unitPrice.ToString(),
        }, Ct);
}
