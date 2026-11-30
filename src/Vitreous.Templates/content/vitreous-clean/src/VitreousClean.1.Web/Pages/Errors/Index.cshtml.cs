using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using VitreousClean._1.Web.Common;

namespace VitreousClean._1.Web.Pages.Errors;

/// <summary>
/// The error page for what the pages don't handle themselves: an exception outside Development
/// (<c>UseExceptionHandler</c>), or a status code without a page, such as a 404 for an address
/// that matches no page (<c>UseStatusCodePagesWithReExecute</c>).
/// </summary>
[IgnoreAntiforgeryToken] // a failed token check shows this page too
public sealed class IndexModel : PageModel
{
    public ErrorViewModel Error { get; private set; } = null!;

    // Any method: the error can happen on a post too.
    public void OnGet(int statusCode = StatusCodes.Status500InternalServerError) => Show(statusCode);

    public void OnPost(int statusCode = StatusCodes.Status500InternalServerError) => Show(statusCode);

    private void Show(int statusCode) =>
        Error = new ErrorViewModel(statusCode, statusCode switch
        {
            StatusCodes.Status404NotFound => "There is no page at this address.",
            < 500                         => "The request can't be processed.",
            _                             => "Something went wrong on our side. Try again in a moment.",
        });
}
