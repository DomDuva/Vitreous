using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace VitreousBlazor._1.Tests;

/// <summary>
/// Requests the pages over HTTP, the way a browser first loads them: the server renders the HTML
/// (prerendering), with routing, the generated dispatcher, the pipeline behaviors and the handlers.
/// What happens after the circuit connects is in <see cref="TodoComponentTests"/>.
/// </summary>
public sealed class TodoPageTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_todo_list_is_the_home_page()
    {
        var html = await _client.GetStringAsync("/", Ct);

        Assert.Contains("<h1>Todos</h1>", html);
    }

    [Fact]
    public async Task The_create_page_has_the_form()
    {
        var html = await _client.GetStringAsync("/todos/create", Ct);

        Assert.Contains("<h1>New todo</h1>", html);
        Assert.Contains("id=\"title\"", html);
    }

    [Fact]
    public async Task An_unknown_todo_shows_the_error_page()
    {
        var response = await _client.GetAsync($"/todos/{Guid.NewGuid()}", Ct);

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
        var response = await _client.PostAsync("/todos/create", new FormUrlEncodedContent(new Dictionary<string, string> { ["Title"] = "Forged" }), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
