using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

namespace Vitreous.UnitTests.Skills;

/// <summary>
/// The agent skills in src/*/skills ship in the Vitreous packages and tell coding agents which
/// API to call. Every Vitreous name they mention must be public API, so renaming or removing one
/// fails here until the skills say the same. The names are checked against the PublicAPI files of
/// every package.
/// </summary>
public sealed partial class SkillsTests
{
    // Interfaces the skills name that aren't Vitreous API: the app's own types and BCL, EF Core and
    // ASP.NET Core and Microsoft.Extensions.AI types. A new one goes here only if it isn't Vitreous.
    private static readonly HashSet<string> KnownExternalTypes =
    [
        "IAppDbContext", "IChatClient", "IClock", "IConfiguration", "IDictionary", "IDs", "IEmailSender",
        "IEntityTypeConfiguration", "IHasDomainEvents", "IOrderRepository", "IReadOnlyCollection", "IRepository",
        "IResult",
    ];

    // Skill name → its folder, across every package that ships skills (src/<package>/skills/<skill>).
    private static readonly Dictionary<string, string> SkillDirectories = Directory
        .GetDirectories(Path.Combine(RepoRoot(), "src"))
        .Select(package => Path.Combine(package, "skills"))
        .Where(Directory.Exists)
        .SelectMany(Directory.GetDirectories)
        .Where(dir => !Path.GetFileName(dir).StartsWith('.'))
        .ToDictionary(dir => Path.GetFileName(dir)!, dir => dir);

    private static readonly string PublicApi = string.Join('\n', Directory
        .GetFiles(Path.Combine(RepoRoot(), "src"), "PublicAPI.*.txt", SearchOption.AllDirectories)
        .Select(File.ReadAllText));

    public static TheoryData<string> Skills() => new(SkillDirectories.Keys.Order());

    [Theory]
    [MemberData(nameof(Skills))]
    public void A_skill_is_named_after_its_folder_and_has_a_description(string skill)
    {
        var text = File.ReadAllText(Path.Combine(SkillDirectories[skill], "SKILL.md"));
        var frontMatter = FrontMatter().Match(text);

        frontMatter.Success.Should().BeTrue("SKILL.md starts with front matter holding name and description");
        frontMatter.Groups["name"].Value.Should().Be(skill, "dotnet-package-skills and Claude Code find a skill by its folder");
        frontMatter.Groups["description"].Value.Length.Should().BeInRange(1, 1024, "agents load a skill by its description, which is limited to 1024 characters");
        skill.Should().StartWith("vitreous-", "a skill in a package is named <package-id>-<skill>");
    }

    [Theory]
    [MemberData(nameof(Skills))]
    public void Registration_methods_in_a_skill_exist(string skill) =>
        Missing(skill, RegistrationMethod(), name => PublicApi.Contains($".{name}(", StringComparison.Ordinal))
            .Should().BeEmpty("every Add/Use/MapVitreous* method a skill names is public API");

    [Theory]
    [MemberData(nameof(Skills))]
    public void Error_factories_in_a_skill_exist(string skill) =>
        Missing(skill, ErrorFactory(), name => PublicApi.Contains($"static Vitreous.Error.{name}(", StringComparison.Ordinal))
            .Should().BeEmpty("every Error factory a skill names is public API");

    [Theory]
    [MemberData(nameof(Skills))]
    public void Vitreous_types_in_a_skill_exist(string skill) =>
        Missing(skill, VitreousType(), name => KnownExternalTypes.Contains(name) || IsPublicType(name))
            .Should().BeEmpty("every Vitreous type a skill names is public API");

    [Theory]
    [MemberData(nameof(Skills))]
    public void Interfaces_in_a_skill_are_Vitreous_API_or_known_external_types(string skill) =>
        Missing(skill, Interface(), name => KnownExternalTypes.Contains(name) || IsPublicType(name))
            .Should().BeEmpty($"an interface that isn't Vitreous API must be listed in {nameof(KnownExternalTypes)}");

    [Theory]
    [MemberData(nameof(Skills))]
    public void Links_between_skill_files_resolve(string skill)
    {
        var directory = SkillDirectories[skill];
        var broken = Files(skill)
            .SelectMany(file => RelativeLink().Matches(File.ReadAllText(file))
                .Select(m => m.Groups["path"].Value)
                .Where(path => !File.Exists(Path.Combine(Path.GetDirectoryName(file)!, path)))
                .Select(path => $"{Path.GetRelativePath(directory, file)} -> {path}"))
            .ToList();

        broken.Should().BeEmpty();
    }

    private static bool IsPublicType(string name) =>
        Regex.IsMatch(PublicApi, $@"(^|[.\s]){Regex.Escape(name)}(<|$|\s|\.|!|\()", RegexOptions.Multiline);

    private static List<string> Missing(string skill, Regex pattern, Func<string, bool> exists) => Files(skill)
        .SelectMany(file => pattern.Matches(File.ReadAllText(file)).Select(m => m.Groups["name"].Value))
        .Distinct()
        .Where(name => !exists(name))
        .Order()
        .ToList();

    private static IEnumerable<string> Files(string skill) =>
        Directory.GetFiles(SkillDirectories[skill], "*.md", SearchOption.AllDirectories);

    private static string RepoRoot([CallerFilePath] string path = "")
    {
        for (var dir = Path.GetDirectoryName(path); dir is not null; dir = Path.GetDirectoryName(dir))
        {
            if (File.Exists(Path.Combine(dir, "Vitreous.slnx")))
                return dir;
        }

        throw new InvalidOperationException($"No Vitreous.slnx above {path}.");
    }

    [GeneratedRegex(@"\A---\nname: (?<name>[^\n]+)\ndescription: (?<description>[^\n]+)\n")]
    private static partial Regex FrontMatter();

    [GeneratedRegex(@"\b(?<name>(?:Add|Use|Map)Vitreous\w*)\b")]
    private static partial Regex RegistrationMethod();

    [GeneratedRegex(@"(?<![\w.])Error\.(?<name>[A-Z]\w*)\(")]
    private static partial Regex ErrorFactory();

    [GeneratedRegex(@"\b(?<name>Vitreous(?:Options|Telemetry|CachingOptions|RedisCachingOptions|DevUIOptions)|\w+HandlerDelegate|StreamQueryHandler|NotificationPublishStrategy)\b")]
    private static partial Regex VitreousType();

    [GeneratedRegex(@"\b(?<name>I[A-Z][a-z]\w*)\b")]
    private static partial Regex Interface();

    [GeneratedRegex(@"\]\((?<path>(?!https?:)[^)#\s]+\.md)\)")]
    private static partial Regex RelativeLink();
}
