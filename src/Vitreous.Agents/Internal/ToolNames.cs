using System.Text;

namespace Vitreous.Agents.Internal;

internal static class ToolNames
{
    // What OpenAI, Anthropic and Gemini all accept for a function name.
    public const int MaxLength = 64;

    /// <summary><c>GetHTTPStatusQuery</c> → <c>get_http_status</c>.</summary>
    public static string FromType(Type type)
    {
        var name = type.Name;
        var tick = name.IndexOf('`');
        if (tick >= 0)
            name = name.Substring(0, tick);

        foreach (var suffix in new[] { "Command", "Query" })
        {
            if (name.Length > suffix.Length && name.EndsWith(suffix, StringComparison.Ordinal))
            {
                name = name.Substring(0, name.Length - suffix.Length);
                break;
            }
        }

        var builder = new StringBuilder(name.Length + 8);
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            if (char.IsUpper(c) && i > 0)
            {
                var previous = name[i - 1];
                var nextIsLower = i + 1 < name.Length && char.IsLower(name[i + 1]);
                if (char.IsLower(previous) || char.IsDigit(previous) || (char.IsUpper(previous) && nextIsLower))
                    builder.Append('_');
            }

            builder.Append(char.ToLowerInvariant(c));
        }

        return builder.ToString();
    }

    public static bool IsValid(string name)
    {
        if (name.Length is 0 or > MaxLength)
            return false;

        foreach (var c in name)
        {
            if (!(c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '-'))
                return false;
        }

        return true;
    }
}
