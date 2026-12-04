using System.Collections.Immutable;
using FluentAssertions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Xunit;

namespace Vitreous.SourceGenerationTests;

/// <summary>
/// <c>[AgentTool]</c> messages (Vitreous.Agents): the generated registration with the doc
/// comments read at build time, and diagnostics VIT004–VIT008.
/// </summary>
public class AgentToolGeneratorTests
{
    private const string Usings = """
        #pragma warning disable VITAGENTS001
        using System.Collections.Generic;
        using System.ComponentModel;
        using System.Text.Json.Serialization;
        using Vitreous;
        using Vitreous.Abstractions;
        using Vitreous.Agents;
        namespace Shop;

        """;

    private static readonly string[] s_agentToolIds = ["VIT004", "VIT005", "VIT006", "VIT007", "VIT008"];

    private sealed record RunResult(ImmutableArray<Diagnostic> Diagnostics, string Registration, ImmutableArray<Diagnostic> Errors)
    {
        public IEnumerable<Diagnostic> AgentToolDiagnostics => Diagnostics.Where(static d => s_agentToolIds.Contains(d.Id));
    }

    private static RunResult Run(
        string source,
        DocumentationMode documentationMode = DocumentationMode.Parse,
        IEnumerable<MetadataReference>? references = null)
    {
        var parseOptions = CSharpParseOptions.Default.WithDocumentationMode(documentationMode);
        var compilation = CSharpCompilation.Create(
            "TestAssembly",
            [CSharpSyntaxTree.ParseText(Usings + source, parseOptions, path: "Tools.cs")],
            references ?? GeneratorTestHelper.DefaultReferences,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        CSharpGeneratorDriver
            .Create([new Vitreous.SourceGeneration.VitreousGenerator().AsSourceGenerator()], parseOptions: parseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var updated, out var diagnostics);

        var registration = updated.SyntaxTrees
            .Single(static t => t.FilePath.EndsWith("VitreousServiceCollectionExtensions.g.cs", StringComparison.Ordinal))
            .ToString();
        var errors = updated.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error).ToImmutableArray();

        return new RunResult(diagnostics, registration, errors);
    }

    // A library compiled without the generator, like a referenced project or package.
    private static MetadataReference Library(string source, IEnumerable<MetadataReference>? references = null) =>
        CSharpCompilation.Create(
                "Shop.Application",
                [CSharpSyntaxTree.ParseText(Usings.Replace("namespace Shop;", "namespace Shop.Application;") + source)],
                references ?? GeneratorTestHelper.DefaultReferences,
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable))
            .ToMetadataReference();

    private const string Tools = """
        /// <summary>Gets an order by its number.</summary>
        /// <param name="Number">The order number, like SO-1001.</param>
        [AgentTool]
        public sealed record GetOrderQuery(string Number) : IQuery<string>;

        /// <summary>Cancels an order.</summary>
        [AgentTool("cancel", Risk = ToolRisk.Destructive)]
        public sealed record CancelOrder(string Number) : ICommand;

        /// <summary>Ships an order with a "tracked" courier \ fast.</summary>
        /// <param name="To">Where to ship it.</param>
        [AgentTool]
        public sealed record ShipOrderCommand(string Number, Address To) : ICommand<int>;

        /// <summary>A postal address.</summary>
        /// <param name="Street">Street and house number.</param>
        public sealed record Address(string Street);

        /// <summary>Finds an address by <c>zip</c>, as an <see cref="Address"/>.</summary>
        [AgentTool]
        public sealed class FindAddressQuery : IQuery<Address>
        {
            /// <summary>The postal code.</summary>
            public string Zip { get; init; } = "";

            [JsonIgnore]
            public object? Ignored { get; set; }
        }
        """;

    [Fact]
    public void RegistersEveryKind_WithTheDocComments()
    {
        var result = Run(Tools);

        result.Errors.Should().BeEmpty();
        result.AgentToolDiagnostics.Should().BeEmpty();
        result.Registration.Should()
            .Contain("#pragma warning disable VITAGENTS001")
            .And.Contain("GeneratedAgentTools.AddCommand<Shop.CancelOrder>(services, new global::Vitreous.Agents.Internal.GeneratedAgentToolDocs(\"Cancels an order.\"));")
            .And.Contain("GeneratedAgentTools.AddQuery<Shop.GetOrderQuery, string>(services, new global::Vitreous.Agents.Internal.GeneratedAgentToolDocs(\"Gets an order by its number.\")")
            .And.Contain(".Property(typeof(Shop.GetOrderQuery), \"Number\", \"The order number, like SO-1001.\")")
            .And.Contain("GeneratedAgentTools.AddCommand<Shop.ShipOrderCommand, int>(services, new global::Vitreous.Agents.Internal.GeneratedAgentToolDocs(\"Ships an order with a \\\"tracked\\\" courier \\\\ fast.\")")
            .And.Contain(".Property(typeof(Shop.ShipOrderCommand), \"To\", \"Where to ship it.\")")
            .And.Contain(".Property(typeof(Shop.Address), \"Street\", \"Street and house number.\")")
            .And.Contain("GeneratedAgentToolDocs(\"Finds an address by zip, as an Address.\")")
            .And.Contain(".Property(typeof(Shop.FindAddressQuery), \"Zip\", \"The postal code.\")")
            .And.Contain("#pragma warning restore VITAGENTS001");
    }

    [Fact]
    public void ReadsDocComments_WithoutGenerateDocumentationFile()
    {
        // Without GenerateDocumentationFile the compiler does not parse doc comments, so symbols
        // have no documentation XML; the generator reads the /// lines itself.
        var withDocs = Run(Tools).Registration;
        var withoutDocs = Run(Tools, DocumentationMode.None);

        withoutDocs.Errors.Should().BeEmpty();
        withoutDocs.Registration.Should().Be(withDocs);
    }

    [Fact]
    public void ToolWithoutDocs_IsRegisteredWithoutThem()
    {
        var result = Run("""
            [AgentTool(Description = "Pings.")]
            public sealed record PingQuery : IQuery<int>;
            """);

        result.Errors.Should().BeEmpty();
        result.Registration.Should().Contain("GeneratedAgentTools.AddQuery<Shop.PingQuery, int>(services, null);");
    }

    [Fact]
    public void WithoutAgentTools_EmitsNoAgentRegistration()
    {
        var result = Run("public sealed record PingQuery : IQuery<int>;");

        result.Registration.Should().NotContain("Agent");
    }

    [Theory]
    [InlineData("VIT004", "[AgentTool(Description = \"x\")] public sealed record Shipped : INotification;", "notifications and stream queries cannot be agent tools")]
    [InlineData("VIT004", "[AgentTool(Description = \"x\")] public sealed record Feed : IStreamQuery<int>;", "notifications and stream queries cannot be agent tools")]
    [InlineData("VIT004", "[AgentTool(Description = \"x\")] public sealed record Both : ICommand, IQuery<int>;", "exactly one of")]
    [InlineData("VIT004", "[AgentTool(Description = \"x\")] public abstract record Base : IQuery<int>;", "it is abstract")]
    [InlineData("VIT004", "[AgentTool(Description = \"x\")] public sealed record Page<T> : IQuery<T>;", "it is generic")]
    [InlineData("VIT004", "public static class Outer { [AgentTool(Description = \"x\")] private sealed record Hidden : IQuery<int>; }", "private or protected")]
    [InlineData("VIT004", "public static class Outer<T> { [AgentTool(Description = \"x\")] public sealed record Nested : IQuery<int>; }", "nested in a generic type")]
    [InlineData("VIT006", "[AgentTool(\"orders.cancel\", Description = \"x\")] public sealed record Cancel : ICommand;", "'orders.cancel' (Shop.Cancel) is not a valid agent tool name")]
    [InlineData("VIT006", "[AgentTool(\"\", Description = \"x\")] public sealed record Cancel : ICommand;", "is not a valid agent tool name")]
    [InlineData("VIT007", "[AgentTool] public sealed record Ping : IQuery<int>;", "Agent tool 'ping' (Shop.Ping) has no description")]
    [InlineData("VIT008", "[AgentTool(Description = \"x\")] public sealed record Save(object Value) : ICommand;", "Parameter 'Value' of agent tool 'save' has type 'object'")]
    [InlineData("VIT008", "[AgentTool(Description = \"x\")] public sealed record Save(Dictionary<int, string> Values) : ICommand;", "has type 'Dictionary<int, string>'")]
    [InlineData("VIT008", "[AgentTool(Description = \"x\")] public sealed record Save(List<object?>? Values) : ICommand;", "Parameter 'Values' of agent tool 'save' has type 'object?'")]
    [InlineData("VIT008", "[AgentTool(Description = \"x\")] public sealed record Save(Inner[] Items) : ICommand; public sealed record Inner(object Value);", "Parameter 'Inner.Value' of agent tool 'save'")]
    public void ReportsInvalidTools(string id, string source, string message)
    {
        var result = Run(source);

        var diagnostic = result.AgentToolDiagnostics.Should().ContainSingle().Subject;
        diagnostic.Id.Should().Be(id);
        diagnostic.GetMessage().Should().Contain(message);
        diagnostic.Location.IsInSource.Should().BeTrue();

        if (diagnostic.Severity == DiagnosticSeverity.Error)
            result.Registration.Should().NotContain("GeneratedAgentTools", "an invalid tool is not registered");
    }

    [Theory]
    [InlineData("/// <summary>Pings.</summary>\n[AgentTool] public sealed record Ping : IQuery<int>;")]
    [InlineData("[AgentTool, Description(\"Pings.\")] public sealed record Ping : IQuery<int>;")]
    [InlineData("[AgentTool(Description = \"Pings.\")] public sealed record Ping(Dictionary<string, List<int>> Values, [property: JsonIgnore] object? Ignored) : IQuery<int>;")]
    public void AcceptsValidTools(string source)
    {
        var result = Run(source);

        result.AgentToolDiagnostics.Should().BeEmpty();
        result.Errors.Should().BeEmpty();
        result.Registration.Should().Contain("AddQuery<Shop.Ping, int>");
    }

    [Fact]
    public void DuplicateNames_AreReportedOnEachTool()
    {
        // GetHTTPStatusQuery is named get_http_status, as the runtime derives it.
        var result = Run("""
            [AgentTool(Description = "x")] public sealed record GetHTTPStatusQuery : IQuery<int>;
            [AgentTool("get_http_status", Description = "x")] public sealed record StatusQuery : IQuery<int>;
            """);

        result.AgentToolDiagnostics.Should().HaveCount(2).And.OnlyContain(d => d.Id == "VIT005" && d.Location.IsInSource);
        result.AgentToolDiagnostics.First().GetMessage().Should()
            .Be("Two or more agent tools are named 'get_http_status': 'Shop.GetHTTPStatusQuery', 'Shop.StatusQuery'. Give each a unique name with [AgentTool(\"...\")].");
    }

    [Fact]
    public void ToolsInReferencedAssemblies_AreRegistered_AndInvalidOnesLeftOut()
    {
        var library = Library("""
            /// <summary>Lists the orders.</summary>
            [AgentTool] public sealed record ListOrdersQuery : IQuery<int>;

            // Reported where it is declared; the host only leaves it out.
            [AgentTool("bad.name")] public sealed record BadName : ICommand;

            // Not public: generated code in another assembly cannot reference it.
            [AgentTool] internal sealed record InternalQuery : IQuery<int>;
            """);

        var result = Run(
            """[AgentTool(Description = "x")] public sealed record PingQuery : IQuery<int>;""",
            references: GeneratorTestHelper.DefaultReferences.Append(library));

        result.Errors.Should().BeEmpty();
        result.AgentToolDiagnostics.Should().BeEmpty();
        result.Registration.Should()
            .Contain("AddQuery<Shop.Application.ListOrdersQuery, int>")
            .And.Contain("AddQuery<Shop.PingQuery, int>")
            .And.NotContain("BadName")
            .And.NotContain("InternalQuery");
    }

    [Fact]
    public void DuplicateNameAcrossAssemblies_IsReported()
    {
        var library = Library("""[AgentTool] public sealed record PingQuery : IQuery<int>;""");

        var result = Run(
            """[AgentTool("ping", Description = "x")] public sealed record Ping : IQuery<int>;""",
            references: GeneratorTestHelper.DefaultReferences.Append(library));

        result.AgentToolDiagnostics.Should().ContainSingle()
            .Which.GetMessage().Should().Contain("'ping': 'Shop.Application.PingQuery', 'Shop.Ping'");
    }

    [Fact]
    public void OlderVitreousAgents_WithoutGeneratedRegistration_StillCompiles()
    {
        // Only the attribute, as in a Vitreous.Agents before the generated registration existed.
        var olderAgents = CSharpCompilation.Create(
                "Vitreous.Agents",
                [CSharpSyntaxTree.ParseText("""
                    namespace Vitreous.Agents;
                    [System.AttributeUsage(System.AttributeTargets.Class | System.AttributeTargets.Struct)]
                    public sealed class AgentToolAttribute : System.Attribute
                    {
                        public AgentToolAttribute() { }
                        public AgentToolAttribute(string name) { }
                        public string? Description { get; set; }
                        public ToolRisk Risk { get; set; }
                    }
                    public enum ToolRisk { Read, Write, Destructive }
                    """)],
                GeneratorTestHelper.DefaultReferences.Where(static r => !string.Equals(Path.GetFileName(r.Display), "Vitreous.Agents.dll", StringComparison.OrdinalIgnoreCase)),
                new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable))
            .ToMetadataReference();

        var result = Run(
            Tools,
            references: GeneratorTestHelper.DefaultReferences
                .Where(static r => !string.Equals(Path.GetFileName(r.Display), "Vitreous.Agents.dll", StringComparison.OrdinalIgnoreCase))
                .Append(olderAgents));

        result.Errors.Should().BeEmpty();
        result.Registration.Should().NotContain("GeneratedAgentTools");
    }
}
