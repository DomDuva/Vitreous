using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using VitreousClean._1.Application.Orders;
using VitreousClean._1.Blazor.Common;
using VitreousClean._1.Blazor.Components.Pages.Orders;

namespace VitreousClean._1.Blazor.Tests;

/// <summary>
/// Renders the interactive pages with bUnit, then types, clicks and submits the way a user does
/// over the circuit. The services bUnit doesn't provide come from the app itself, so the
/// components send their messages through the real dispatcher, behaviors, handlers and database.
/// </summary>
public sealed class OrderComponentTests : IClassFixture<WebFactory>, IAsyncDisposable
{
    private readonly BunitContext _bunit = new();
    private readonly AsyncServiceScope _scope;

    public OrderComponentTests(WebFactory factory)
    {
        // A scope of the app's services for each test, like the circuit's scope in the browser.
        _scope = factory.Services.CreateAsyncScope();
        _bunit.Services.AddFallbackServiceProvider(_scope.ServiceProvider);
    }

    // Bunit has a TestContext too: the name of its test base class before BunitContext.
    private static CancellationToken Ct => Xunit.TestContext.Current.CancellationToken;

    [Fact]
    public void Placing_an_order_opens_it()
    {
        var page = FillPlaceForm(quantity: "2", unitPrice: "49.90");

        page.Find("form").Submit();

        var navigation = _bunit.Services.GetRequiredService<NavigationManager>();
        page.WaitForAssertion(() => Assert.Matches("/orders/[0-9a-f-]{36}$", navigation.Uri));
    }

    [Fact]
    public void An_order_with_invalid_input_shows_the_errors_on_the_form()
    {
        var page = FillPlaceForm(quantity: "0", unitPrice: "49.90");

        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll(".validation-errors li")));
        Assert.Contains("invalid", page.Find("#quantity").ClassList);
    }

    [Fact]
    public void An_order_that_breaks_a_business_rule_shows_the_error_on_the_form()
    {
        // Passes the validator: that a price has at most two decimals is a rule of the domain.
        var page = FillPlaceForm(quantity: "1", unitPrice: "0.001");

        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.Contains("at most two decimals", page.Find(".validation-errors").TextContent));
    }

    [Fact]
    public async Task Shipping_an_order_updates_the_page()
    {
        var id   = await PlaceOrder();
        var page = _bunit.Render<Details>(p => p.Add(d => d.Id, id));
        page.WaitForAssertion(() => Assert.Equal("Placed", page.Find(".badge").TextContent));

        page.Find("button").Click();

        page.WaitForAssertion(() => Assert.Equal("Shipped", page.Find(".badge").TextContent));
        Assert.Empty(page.FindAll("button"));
    }

    [Fact]
    public async Task An_order_ships_once()
    {
        // Two tabs show the same order with its button.
        var id     = await PlaceOrder();
        var first  = _bunit.Render<Details>(p => p.Add(d => d.Id, id));
        var second = _bunit.Render<Details>(p => p.Add(d => d.Id, id));
        first.WaitForAssertion(() => Assert.NotEmpty(first.FindAll("button")));
        second.WaitForAssertion(() => Assert.NotEmpty(second.FindAll("button")));

        first.Find("button").Click();
        first.WaitForAssertion(() => Assert.Equal("Shipped", first.Find(".badge").TextContent));
        second.Find("button").Click();

        second.WaitForAssertion(() => Assert.Contains("was shipped already", second.Markup));
        Assert.Contains("Error 409", second.Markup);
    }

    [Fact]
    public void An_unknown_order_shows_the_error()
    {
        var page = _bunit.Render<Details>(p => p.Add(d => d.Id, Guid.NewGuid()));

        page.WaitForAssertion(() => Assert.Contains("was not found", page.Markup));
    }

    public async ValueTask DisposeAsync()
    {
        await _bunit.DisposeAsync();
        await _scope.DisposeAsync();
    }

    // Number inputs take invariant numbers, like a browser sends them.
    private IRenderedComponent<Place> FillPlaceForm(string quantity, string unitPrice)
    {
        var page = _bunit.Render<Place>();
        page.Find("#customer-email").Change("ada@example.com");
        page.Find("#product").Change("Keyboard");
        page.Find("#quantity").Change(quantity);
        page.Find("#unit-price").Change(unitPrice);
        return page;
    }

    private async Task<Guid> PlaceOrder()
    {
        var placed = await _scope.ServiceProvider.GetRequiredService<ScopedSender>().Send(
            new PlaceOrderCommand("ada@example.com", "EUR", [new PlaceOrderLine("Keyboard", 1, 10m)]), Ct);
        return placed.Value;
    }
}
