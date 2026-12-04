using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Vitreous.Agents.Internal;

namespace Vitreous.AgentsTests;

/// <summary>Builds a container with the generated Vitreous handlers and the scanned agent tools.</summary>
internal static class TestHost
{
    public static ServiceProvider Create(
        Action<VitreousAgentToolOptions>? configure = null,
        CapturingLoggerFactory? logs = null,
        Action<IServiceCollection>? services = null)
    {
        var collection = new ServiceCollection();
        collection.AddSingleton<OrderStore>();
        collection.AddScoped<ScopedMarker>();
        collection.AddSingleton<ILoggerFactory>(logs ?? new CapturingLoggerFactory());
        collection.AddVitreousHandlers();
        collection.AddVitreousAgentTools(configure ?? (_ => { }), typeof(TestHost).Assembly);
        services?.Invoke(collection);
        return collection.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    /// <summary>
    /// The generated handlers without the agent tools the generator also registers, for tests of
    /// the explicit and scanning registrations.
    /// </summary>
    public static IServiceCollection AddVitreousHandlersWithoutAgentTools(this IServiceCollection services)
    {
        services.AddVitreousHandlers();
        services.RemoveAll<AgentToolRegistration>();
        return services;
    }

    public static AIFunction Tool(this ServiceProvider provider, string name)
    {
        provider.GetRequiredService<IVitreousAgentTools>().TryGetTool(name, out var tool).Should().BeTrue();
        return tool!;
    }

    public static async Task<JsonElement> Call(this AIFunction tool, object? arguments = null, IDictionary<object, object?>? context = null)
    {
        var args = new AIFunctionArguments(arguments is null
            ? new Dictionary<string, object?>()
            : JsonSerializer.SerializeToElement(arguments).Deserialize<Dictionary<string, object?>>()!);

        if (context is not null)
            args.Context = context;

        var result = await tool.InvokeAsync(args);
        return result.Should().BeOfType<JsonElement>().Subject;
    }
}

internal sealed class CapturingLoggerFactory : ILoggerFactory
{
    private readonly List<(LogLevel Level, string Message, Exception? Exception)> _entries = [];

    public IReadOnlyList<(LogLevel Level, string Message, Exception? Exception)> Entries
    {
        get { lock (_entries) return _entries.ToArray(); }
    }

    private readonly List<(string Category, LogLevel Level, string Message)> _categorized = [];

    /// <summary>Every entry with its logger category.</summary>
    public IReadOnlyList<(string Category, LogLevel Level, string Message)> Categorized
    {
        get { lock (_entries) return _categorized.ToArray(); }
    }

    public ILogger CreateLogger(string categoryName) => new Logger(this, categoryName);

    public void AddProvider(ILoggerProvider provider) { }

    public void Dispose() { }

    private sealed class Logger(CapturingLoggerFactory owner, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var message = formatter(state, exception);
            lock (owner._entries)
            {
                owner._entries.Add((logLevel, message, exception));
                owner._categorized.Add((category, logLevel, message));
            }
        }
    }
}
