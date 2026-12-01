using Microsoft.AspNetCore.Components.Forms;
using Vitreous;

namespace VitreousClean._1.Blazor.Common;

/// <summary>
/// Puts a failed <see cref="Result"/> back on an <c>EditForm</c>. Handlers know nothing about
/// components: they return an <see cref="Error"/>, and a validation error becomes messages here,
/// which the form shows next to its fields and in its <c>ValidationSummary</c>.
/// </summary>
public static class ValidationMessageStoreExtensions
{
    /// <summary>
    /// Adds a validation error to <paramref name="messages"/> and returns <see langword="true"/>.
    /// Returns <see langword="false"/> for any other error, which isn't about the input: show it
    /// with <c>ErrorView</c> instead.
    /// </summary>
    /// <param name="model">The object the form edits. A failure goes on its property of the same name.</param>
    /// <param name="fieldName">Renames a failure's property when the form's fields are named differently.</param>
    public static bool AddErrors(this ValidationMessageStore messages, Error error, object model, Func<string, string>? fieldName = null)
    {
        // Validation errors carry their messages per property: each one goes on its field.
        if (error.Extensions?.GetValueOrDefault("failures") is IReadOnlyDictionary<string, string[]> failures)
        {
            foreach (var (property, texts) in failures)
                messages.Add(new FieldIdentifier(model, fieldName?.Invoke(property) ?? property), texts);

            return true;
        }

        // A validation error without properties is about the form as a whole.
        if (error.Code == "VALIDATION")
        {
            messages.Add(new FieldIdentifier(model, string.Empty), error.Message);
            return true;
        }

        return false;
    }
}
