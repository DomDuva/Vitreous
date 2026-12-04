using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Vitreous.Agents.Internal;

namespace Vitreous.Agents;

/// <summary>Registers Vitreous agent tools.</summary>
public static class VitreousAgentToolsServiceCollectionExtensions
{
    private const string ReflectionMessage =
        "Scanning assemblies for [AgentTool] messages uses reflection. For trimmed or Native AOT apps, " +
        "register each tool with AddVitreousAgentCommand or AddVitreousAgentQuery instead.";

    /// <summary>
    /// Registers <see cref="IVitreousAgentTools"/> with default options. Add the tools with the
    /// assembly-scanning overload or with <see cref="AddVitreousAgentCommand{TCommand, TResult}"/>,
    /// <see cref="AddVitreousAgentCommand{TCommand}"/> and <see cref="AddVitreousAgentQuery{TQuery, TResult}"/>.
    /// </summary>
    /// <remarks>
    /// Vitreous itself must be registered too (<c>AddVitreousHandlers</c>): each tool call sends its
    /// message through <see cref="ISender"/> in a new DI scope.
    /// </remarks>
    public static IServiceCollection AddVitreousAgentTools(this IServiceCollection services) =>
        services.AddVitreousAgentToolsCore(configure: null);

    /// <summary>
    /// Registers <see cref="IVitreousAgentTools"/> and applies <paramref name="configure"/>. Add the
    /// tools with the assembly-scanning overload or with <see cref="AddVitreousAgentCommand{TCommand, TResult}"/>,
    /// <see cref="AddVitreousAgentCommand{TCommand}"/> and <see cref="AddVitreousAgentQuery{TQuery, TResult}"/>.
    /// </summary>
    /// <remarks>
    /// Vitreous itself must be registered too (<c>AddVitreousHandlers</c>): each tool call sends its
    /// message through <see cref="ISender"/> in a new DI scope. Calling this more than once applies
    /// each <paramref name="configure"/> to the same options.
    /// </remarks>
    public static IServiceCollection AddVitreousAgentTools(
        this IServiceCollection services,
        Action<VitreousAgentToolOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        return services.AddVitreousAgentToolsCore(configure);
    }

    private static IServiceCollection AddVitreousAgentToolsCore(
        this IServiceCollection services,
        Action<VitreousAgentToolOptions>? configure)
    {
        ArgumentNullException.ThrowIfNull(services);

        var options = services
            .Where(d => d.ServiceType == typeof(VitreousAgentToolOptions))
            .Select(d => d.ImplementationInstance)
            .OfType<VitreousAgentToolOptions>()
            .FirstOrDefault();

        if (options is null)
        {
            options = new VitreousAgentToolOptions();
            services.AddSingleton(options);
        }

        configure?.Invoke(options);

        services.TryAddSingleton<IVitreousAgentTools>(sp => new VitreousAgentTools(
            sp.GetServices<AgentToolRegistration>(),
            sp.GetRequiredService<VitreousAgentToolOptions>(),
            sp.GetRequiredService<IServiceScopeFactory>(),
            sp.GetService<ILoggerFactory>() ?? NullLoggerFactory.Instance,
            sp.GetService<TimeProvider>() ?? TimeProvider.System));

        services.TryAddEnumerable(ServiceDescriptor.Singleton<IAgentToolAuditSink, LoggingAuditSink>(
            sp => new LoggingAuditSink(sp.GetService<ILoggerFactory>() ?? NullLoggerFactory.Instance)));

        return services;
    }

    /// <summary>
    /// Registers <see cref="IVitreousAgentTools"/> with every <see cref="AgentToolAttribute"/>
    /// command and query found in <paramref name="assemblies"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// No assemblies were given, or an <see cref="AgentToolAttribute"/> is on a type that is not an
    /// <see cref="ICommand"/>, <see cref="ICommand{TResult}"/> or <see cref="IQuery{TResult}"/>.
    /// </exception>
    [RequiresUnreferencedCode(ReflectionMessage)]
    [RequiresDynamicCode(ReflectionMessage)]
    public static IServiceCollection AddVitreousAgentTools(
        this IServiceCollection services,
        params Assembly[] assemblies)
        => services.AddVitreousAgentTools(configure: null, assemblies);

    /// <summary>
    /// Registers <see cref="IVitreousAgentTools"/>, applies <paramref name="configure"/>, and adds every
    /// <see cref="AgentToolAttribute"/> command and query found in <paramref name="assemblies"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// No assemblies were given, or an <see cref="AgentToolAttribute"/> is on a type that is not an
    /// <see cref="ICommand"/>, <see cref="ICommand{TResult}"/> or <see cref="IQuery{TResult}"/>.
    /// </exception>
    [RequiresUnreferencedCode(ReflectionMessage)]
    [RequiresDynamicCode(ReflectionMessage)]
    public static IServiceCollection AddVitreousAgentTools(
        this IServiceCollection services,
        Action<VitreousAgentToolOptions>? configure,
        params Assembly[] assemblies)
    {
        ArgumentNullException.ThrowIfNull(services);

        if (assemblies is null || assemblies.Length == 0)
        {
            throw new InvalidOperationException(
                "AddVitreousAgentTools() was given no assemblies to scan. Pass the assemblies that " +
                "contain your [AgentTool] messages, e.g. services.AddVitreousAgentTools(typeof(Program).Assembly).");
        }

        services.AddVitreousAgentToolsCore(configure);

        foreach (var type in assemblies.Distinct().SelectMany(GetLoadableTypes))
        {
            if (type.GetCustomAttribute<AgentToolAttribute>(inherit: false) is null)
                continue;

            RegisterScanned(services, type);
        }

        return services;
    }

    /// <summary>Registers <typeparamref name="TCommand"/> as an agent tool. Trim- and AOT-safe.</summary>
    /// <remarks>The type must have an <see cref="AgentToolAttribute"/>.</remarks>
    public static IServiceCollection AddVitreousAgentCommand<TCommand, TResult>(this IServiceCollection services)
        where TCommand : ICommand<TResult>
    {
        ArgumentNullException.ThrowIfNull(services);
        return AddCommandTool<TCommand, TResult>(services, docs: null);
    }

    /// <summary>Registers <typeparamref name="TCommand"/>, a command with no result, as an agent tool. Trim- and AOT-safe.</summary>
    /// <remarks>The type must have an <see cref="AgentToolAttribute"/>. A successful call returns <c>{"ok":true}</c>.</remarks>
    public static IServiceCollection AddVitreousAgentCommand<TCommand>(this IServiceCollection services)
        where TCommand : ICommand
    {
        ArgumentNullException.ThrowIfNull(services);
        return AddCommandTool<TCommand>(services, docs: null);
    }

    /// <summary>Registers <typeparamref name="TQuery"/> as an agent tool. Trim- and AOT-safe.</summary>
    /// <remarks>The type must have an <see cref="AgentToolAttribute"/>.</remarks>
    public static IServiceCollection AddVitreousAgentQuery<TQuery, TResult>(this IServiceCollection services)
        where TQuery : IQuery<TResult>
    {
        ArgumentNullException.ThrowIfNull(services);
        return AddQueryTool<TQuery, TResult>(services, docs: null);
    }

    internal static IServiceCollection AddCommandTool<TCommand, TResult>(IServiceCollection services, GeneratedAgentToolDocs? docs)
        where TCommand : ICommand<TResult>
    {
        services.AddSingleton<AgentToolRegistration>(new AgentToolRegistration<TCommand, TResult>(
            AgentToolKind.Command,
            static (sender, command, ct) => sender.Send(command, ct),
            docs));
        return services;
    }

    internal static IServiceCollection AddCommandTool<TCommand>(IServiceCollection services, GeneratedAgentToolDocs? docs)
        where TCommand : ICommand
    {
        services.AddSingleton<AgentToolRegistration>(new AgentToolRegistration<TCommand, Unit>(
            AgentToolKind.Command,
            static async (sender, command, ct) =>
            {
                var result = await sender.Send(command, ct).ConfigureAwait(false);
                return result.IsSuccess ? Result<Unit>.Ok(Unit.Value) : Result<Unit>.Fail(result.Error);
            },
            docs));
        return services;
    }

    internal static IServiceCollection AddQueryTool<TQuery, TResult>(IServiceCollection services, GeneratedAgentToolDocs? docs)
        where TQuery : IQuery<TResult>
    {
        services.AddSingleton<AgentToolRegistration>(new AgentToolRegistration<TQuery, TResult>(
            AgentToolKind.Query,
            static (sender, query, ct) => sender.Send(query, ct),
            docs));
        return services;
    }

    [RequiresUnreferencedCode(ReflectionMessage)]
    [RequiresDynamicCode(ReflectionMessage)]
    private static void RegisterScanned(IServiceCollection services, Type type)
    {
        if (type.IsAbstract || type.IsInterface || type.IsGenericTypeDefinition)
            throw new InvalidOperationException($"[AgentTool] is on {type}, which is abstract, an interface or an open generic type.");

        var interfaces = type.GetInterfaces();
        var matches = new List<(string Method, Type[] TypeArguments)>();

        foreach (var contract in interfaces.Where(i => i.IsGenericType))
        {
            var definition = contract.GetGenericTypeDefinition();
            if (definition == typeof(ICommand<>))
                matches.Add((nameof(AddVitreousAgentCommand), [type, contract.GetGenericArguments()[0]]));
            else if (definition == typeof(IQuery<>))
                matches.Add((nameof(AddVitreousAgentQuery), [type, contract.GetGenericArguments()[0]]));
        }

        if (interfaces.Contains(typeof(ICommand)))
            matches.Add((nameof(AddVitreousAgentCommand), [type]));

        if (matches.Count != 1)
        {
            throw new InvalidOperationException(
                $"[AgentTool] is on {type}, which must implement exactly one of ICommand, ICommand<TResult> " +
                "or IQuery<TResult>. Notifications and stream queries cannot be agent tools.");
        }

        var (methodName, typeArguments) = matches[0];
        var method = typeof(VitreousAgentToolsServiceCollectionExtensions)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Single(m => m.Name == methodName && m.GetGenericArguments().Length == typeArguments.Length)
            .MakeGenericMethod(typeArguments);

        method.Invoke(null, [services]);
    }

    [RequiresUnreferencedCode(ReflectionMessage)]
    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.Where(t => t is not null)!;
        }
    }
}
