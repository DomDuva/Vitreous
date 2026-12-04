using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text;
using System.Xml.Linq;

namespace Vitreous.Agents.Internal;

/// <summary>
/// Reads summaries from the XML documentation file next to an assembly (written when the
/// project sets <c>GenerateDocumentationFile</c>), so tool and parameter descriptions can come
/// from doc comments. Returns <see langword="null"/> when there is no file, as in single-file
/// and Native AOT apps.
/// </summary>
internal static class XmlDocumentation
{
    private static readonly ConcurrentDictionary<Assembly, IReadOnlyDictionary<string, XElement>> _files = new();

    /// <summary>The <c>&lt;summary&gt;</c> of a type.</summary>
    public static string? ForType(Type type) =>
        Summary(Member(type.Assembly, "T:" + TypeId(type)));

    /// <summary>
    /// The <c>&lt;summary&gt;</c> of a property, else the declaring type's
    /// <c>&lt;param&gt;</c> of the same name (a record's positional parameter).
    /// </summary>
    public static string? ForProperty(Type declaringType, string propertyName)
    {
        var typeId = TypeId(declaringType);
        var summary = Summary(Member(declaringType.Assembly, "P:" + typeId + "." + propertyName));
        if (summary is not null)
            return summary;

        var param = Member(declaringType.Assembly, "T:" + typeId)?
            .Elements("param")
            .FirstOrDefault(p => (string?)p.Attribute("name") == propertyName);

        return param is null ? null : Text(param);
    }

    private static string TypeId(Type type) =>
        (type.IsGenericType ? type.GetGenericTypeDefinition() : type).FullName?.Replace('+', '.') ?? type.Name;

    private static XElement? Member(Assembly assembly, string id) =>
        _files.GetOrAdd(assembly, Load).TryGetValue(id, out var member) ? member : null;

    private static string? Summary(XElement? member) =>
        member?.Element("summary") is { } summary ? Text(summary) : null;

    [UnconditionalSuppressMessage("SingleFile", "IL3000",
        Justification = "Location is empty in single-file apps, which then have no XML docs.")]
    private static IReadOnlyDictionary<string, XElement> Load(Assembly assembly)
    {
        var members = new Dictionary<string, XElement>(StringComparer.Ordinal);
        try
        {
            var location = assembly.IsDynamic ? "" : assembly.Location;
            if (location.Length == 0)
                return members;

            var path = Path.ChangeExtension(location, ".xml");
            if (!File.Exists(path))
                return members;

            foreach (var member in XDocument.Load(path).Descendants("member"))
            {
                if ((string?)member.Attribute("name") is { } name)
                    members[name] = member;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Xml.XmlException)
        {
            // An unreadable docs file means no descriptions, not a failed startup.
        }

        return members;
    }

    // Flattens the doc XML to one line: <see cref="T:A.B"/> becomes "B", <c>x</c> becomes "x".
    private static string? Text(XElement element)
    {
        var builder = new StringBuilder();
        Append(builder, element);
        var text = string.Join(" ", builder.ToString().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Length == 0 ? null : text;
    }

    private static void Append(StringBuilder builder, XElement element)
    {
        foreach (var node in element.Nodes())
        {
            switch (node)
            {
                case XText text:
                    builder.Append(text.Value);
                    break;
                case XElement { Name.LocalName: "see" or "seealso" } see when !see.Nodes().Any():
                    var reference = (string?)see.Attribute("cref") ?? (string?)see.Attribute("langword") ?? (string?)see.Attribute("href") ?? "";
                    var colon = reference.IndexOf(':');
                    var dot = reference.LastIndexOf('.');
                    builder.Append(reference.Substring(Math.Max(colon, dot) + 1));
                    break;
                case XElement { Name.LocalName: "paramref" or "typeparamref" } paramRef:
                    builder.Append((string?)paramRef.Attribute("name"));
                    break;
                case XElement child:
                    Append(builder, child);
                    break;
            }
        }
    }
}
