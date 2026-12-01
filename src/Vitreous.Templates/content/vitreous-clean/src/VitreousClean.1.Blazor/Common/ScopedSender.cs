using System.Runtime.CompilerServices;
using Vitreous;
using Vitreous.Abstractions;

namespace VitreousClean._1.Blazor.Common;

/// <summary>
/// Sends every message in a DI scope of its own, the way every HTTP request gets one. Components
/// inject this class instead of <see cref="ISender"/>.
/// </summary>
/// <remarks>
/// An interactive component lives in the circuit, which lasts as long as the browser tab, and so
/// does the circuit's DI scope. An <see cref="ISender"/> injected there would resolve the handlers
/// once for the whole tab: a scoped dependency such as a DbContext would serve every operation,
/// and two at once on a double click. Here each message gets new handlers and dependencies, which
/// are disposed when it is done. (<c>OwningComponentBase</c> would give each component a scope,
/// which still lives as long as the page is open.)
/// </remarks>
public sealed class ScopedSender(IServiceScopeFactory scopes) : ISender
{
    public async ValueTask<Result<TResult>> Send<TResult>(ICommand<TResult> command, CancellationToken ct = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(command, ct);
    }

    public async ValueTask<Result> Send(ICommand command, CancellationToken ct = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(command, ct);
    }

    public async ValueTask<Result<TResult>> Send<TResult>(IQuery<TResult> query, CancellationToken ct = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(query, ct);
    }

    /// <summary>
    /// Opens a stream query in a scope that is disposed once the stream is read to the end, or the
    /// loop that reads it ends early. Read every stream you open.
    /// </summary>
    public async ValueTask<Result<IAsyncEnumerable<TResult>>> CreateStream<TResult>(IStreamQuery<TResult> query, CancellationToken ct = default)
    {
        var scope  = scopes.CreateAsyncScope();
        var stream = await scope.ServiceProvider.GetRequiredService<ISender>().CreateStream(query, ct);
        if (stream.IsFailure)
        {
            await scope.DisposeAsync();
            return stream.Error;
        }

        return Result<IAsyncEnumerable<TResult>>.Ok(ReadThenDispose(scope, stream.Value, ct));
    }

    private static async IAsyncEnumerable<T> ReadThenDispose<T>(
        AsyncServiceScope scope,
        IAsyncEnumerable<T> items,
        [EnumeratorCancellation] CancellationToken ct)
    {
        await using (scope)
        {
            await foreach (var item in items.WithCancellation(ct))
                yield return item;
        }
    }
}
