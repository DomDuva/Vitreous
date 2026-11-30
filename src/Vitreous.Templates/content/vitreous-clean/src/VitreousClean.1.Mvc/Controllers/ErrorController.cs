using Microsoft.AspNetCore.Mvc;
using VitreousClean._1.Mvc.Common;

namespace VitreousClean._1.Mvc.Controllers;

/// <summary>
/// The error page for what the controllers don't handle themselves: an exception outside
/// Development (<c>UseExceptionHandler</c>), or a status code without a page, such as a 404 for an
/// address that matches no action (<c>UseStatusCodePagesWithReExecute</c>).
/// </summary>
[IgnoreAntiforgeryToken] // a failed token check shows this page too
public sealed class ErrorController : Controller
{
    [Route("/error/{statusCode:int?}")]
    public IActionResult Index(int statusCode = StatusCodes.Status500InternalServerError) =>
        View("Error", new ErrorViewModel(statusCode, statusCode switch
        {
            StatusCodes.Status404NotFound => "There is no page at this address.",
            < 500                         => "The request can't be processed.",
            _                             => "Something went wrong on our side. Try again in a moment.",
        }));
}
