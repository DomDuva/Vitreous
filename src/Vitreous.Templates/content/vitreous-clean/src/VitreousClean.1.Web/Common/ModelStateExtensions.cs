using Microsoft.AspNetCore.Mvc.ModelBinding;
using Vitreous;

namespace VitreousClean._1.Web.Common;

/// <summary>
/// Puts a failed <see cref="Result"/> back on the form. Handlers know nothing about pages: they
/// return an <see cref="Error"/>, and a validation error becomes ModelState errors here, so the view
/// shows them the same way as a model binding error.
/// </summary>
public static class ModelStateExtensions
{
    /// <summary>
    /// Adds a validation error to <paramref name="modelState"/> and returns <see langword="true"/>.
    /// Returns <see langword="false"/> for any other error, which isn't about the input: show it with
    /// <see cref="ErrorViewExtensions.ToErrorView"/> instead.
    /// </summary>
    /// <param name="prefix">The name of the bound model when the fields are named after it, such as <c>Input</c> for <c>Input.Title</c>.</param>
    public static bool AddErrors(this ModelStateDictionary modelState, Error error, string? prefix = null)
    {
        // Validation errors carry their messages per property: each one goes on its field.
        if (error.Extensions?.GetValueOrDefault("failures") is IReadOnlyDictionary<string, string[]> failures)
        {
            foreach (var (property, messages) in failures)
            {
                foreach (var message in messages)
                    modelState.AddModelError(string.IsNullOrEmpty(prefix) ? property : $"{prefix}.{property}", message);
            }

            return true;
        }

        // A validation error without properties is about the form as a whole.
        if (error.Code == "VALIDATION")
        {
            modelState.AddModelError(string.Empty, error.Message);
            return true;
        }

        return false;
    }
}
