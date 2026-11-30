using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace VitreousMvc._1.Tests;

/// <summary>
/// Runs the whole app in memory: routing, the controllers, the generated dispatcher, the pipeline
/// behaviors, the handlers and the views, called over HTTP the way a browser calls them.
/// </summary>
public sealed class TodoPageTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    // Follows redirects and keeps cookies, like a browser.
    private readonly HttpClient _client = factory.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_todo_list_is_the_home_page()
    {
        var html = await _client.GetStringAsync("/", Ct);

        Assert.Contains("<h1>Todos</h1>", html);
    }

    [Fact]
    public async Task A_created_todo_is_shown_after_the_redirect()
    {
        var response = await CreateTodo("Write the first feature");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.StartsWith("/Todos/Details/", response.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("<h1>Write the first feature</h1>", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task A_todo_without_a_title_goes_back_to_the_form_with_the_error()
    {
        var response = await CreateTodo("");

        var html = await response.Content.ReadAsStringAsync(Ct);
        Assert.Equal("/Todos/Create", response.RequestMessage!.RequestUri!.AbsolutePath);
        Assert.Contains("validation-summary-errors", html);
    }

    [Fact]
    public async Task A_form_post_without_the_antiforgery_token_is_rejected()
    {
        var response = await _client.PostAsync("/Todos/Create", new FormUrlEncodedContent(new Dictionary<string, string> { ["Title"] = "Forged" }), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_unknown_todo_shows_the_error_page()
    {
        var response = await _client.GetAsync($"/Todos/Details/{Guid.NewGuid()}", Ct);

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
    public async Task Completing_a_todo_marks_it_done()
    {
        var details = (await CreateTodo("Ship it")).RequestMessage!.RequestUri!.AbsolutePath;
        var id      = details.Split('/')[^1];

        var response = await _client.PostFormAsync(details, $"/Todos/Complete/{id}", new Dictionary<string, string>(), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("""<span class="badge done">Done</span>""", await response.Content.ReadAsStringAsync(Ct));
    }

    private Task<HttpResponseMessage> CreateTodo(string title) =>
        _client.PostFormAsync("/Todos/Create", "/Todos/Create", new Dictionary<string, string> { ["Title"] = title }, Ct);
}
