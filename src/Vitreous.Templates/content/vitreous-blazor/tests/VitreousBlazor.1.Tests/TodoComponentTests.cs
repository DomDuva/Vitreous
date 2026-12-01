using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using VitreousBlazor._1.Common;
using VitreousBlazor._1.Features.Todos;

namespace VitreousBlazor._1.Tests;

/// <summary>
/// Renders the interactive pages with bUnit, then types, clicks and submits the way a user does
/// over the circuit. The services bUnit doesn't provide come from the app itself, so the
/// components send their messages through the real dispatcher, behaviors and handlers.
/// </summary>
public sealed class TodoComponentTests : IClassFixture<WebApplicationFactory<Program>>, IAsyncDisposable
{
    private readonly BunitContext _bunit = new();
    private readonly AsyncServiceScope _scope;

    public TodoComponentTests(WebApplicationFactory<Program> factory)
    {
        // A scope of the app's services for each test, like the circuit's scope in the browser.
        _scope = factory.Services.CreateAsyncScope();
        _bunit.Services.AddFallbackServiceProvider(_scope.ServiceProvider);
    }

    // Bunit has a TestContext too: the name of its test base class before BunitContext.
    private static CancellationToken Ct => Xunit.TestContext.Current.CancellationToken;

    [Fact]
    public void Creating_a_todo_opens_it()
    {
        var page = _bunit.Render<Create>();

        page.Find("#title").Change("Write the first feature");
        page.Find("form").Submit();

        var navigation = _bunit.Services.GetRequiredService<NavigationManager>();
        page.WaitForAssertion(() => Assert.Matches("/todos/[0-9a-f-]{36}$", navigation.Uri));
    }

    [Fact]
    public void A_todo_without_a_title_shows_the_error_on_the_form()
    {
        var page = _bunit.Render<Create>();

        page.Find("#title").Change("");
        page.Find("form").Submit();

        page.WaitForAssertion(() => Assert.NotEmpty(page.FindAll(".validation-errors li")));
#if (UseValidation)
        // The validator names the property, so the field is outlined too.
        Assert.Contains("invalid", page.Find("#title").ClassList);
#endif
    }

    [Fact]
    public async Task Completing_a_todo_marks_it_done()
    {
        var id   = await CreateTodo("Ship it");
        var page = _bunit.Render<Details>(p => p.Add(d => d.Id, id));
        page.WaitForAssertion(() => Assert.Equal("To do", page.Find(".badge").TextContent));

        page.Find("button").Click();

        page.WaitForAssertion(() => Assert.Equal("Done", page.Find(".badge").TextContent));
        Assert.Empty(page.FindAll("button"));
    }

    [Fact]
    public void An_unknown_todo_shows_the_error()
    {
        var page = _bunit.Render<Details>(p => p.Add(d => d.Id, Guid.NewGuid()));

        page.WaitForAssertion(() => Assert.Contains("was not found", page.Markup));
    }

    public async ValueTask DisposeAsync()
    {
        await _bunit.DisposeAsync();
        await _scope.DisposeAsync();
    }

    private async Task<Guid> CreateTodo(string title)
    {
        var created = await _scope.ServiceProvider.GetRequiredService<ScopedSender>().Send(new CreateTodoCommand(title), Ct);
        return created.Value.Id;
    }
}
