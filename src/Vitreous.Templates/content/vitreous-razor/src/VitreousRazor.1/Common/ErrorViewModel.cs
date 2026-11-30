using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.WebUtilities;
using Vitreous;

namespace VitreousRazor._1.Common;

/// <summary>What the error page (<c>Features/Shared/Error.cshtml</c>) shows.</summary>
public sealed record ErrorViewModel(int StatusCode, string Message)
{
    public string Title => ReasonPhrases.GetReasonPhrase(StatusCode);
}

public static class ErrorViewExtensions
{
    /// <summary>
    /// Renders the error page for an error that isn't about the input, such as a todo that doesn't
    /// exist. The <see cref="Error.Code"/> picks the status code.
    /// </summary>
    public static ViewResult ToErrorView(this Error error, ViewDataDictionary viewData)
    {
        var statusCode = error.Code switch
        {
            "VALIDATION"   => StatusCodes.Status400BadRequest,
            "NOT_FOUND"    => StatusCodes.Status404NotFound,
            "UNAUTHORIZED" => StatusCodes.Status401Unauthorized,
            "CONFLICT"     => StatusCodes.Status409Conflict,
            _              => StatusCodes.Status500InternalServerError,
        };

        return new ViewResult
        {
            ViewName   = "Error",
            ViewData   = new ViewDataDictionary<ErrorViewModel>(viewData, new ErrorViewModel(statusCode, error.Message)),
            StatusCode = statusCode,
        };
    }
}
