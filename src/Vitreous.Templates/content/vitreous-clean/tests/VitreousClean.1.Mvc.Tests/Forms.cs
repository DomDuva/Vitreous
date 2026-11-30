using System.Text.RegularExpressions;

namespace VitreousClean._1.Mvc.Tests;

/// <summary>
/// Posts a form the way a browser does: first it loads the page the form is on, which sets the
/// antiforgery cookie and holds the matching token in a hidden field, then it posts both.
/// </summary>
internal static partial class Forms
{
    public static async Task<HttpResponseMessage> PostFormAsync(
        this HttpClient client,
        string page,
        string action,
        IReadOnlyDictionary<string, string> fields,
        CancellationToken ct)
    {
        var html  = await client.GetStringAsync(page, ct);
        var token = AntiforgeryToken().Match(html);
        Assert.True(token.Success, $"{page} has no antiforgery token.");

        var form = new Dictionary<string, string>(fields) { ["__RequestVerificationToken"] = token.Groups[1].Value };
        return await client.PostAsync(action, new FormUrlEncodedContent(form), ct);
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryToken();
}
