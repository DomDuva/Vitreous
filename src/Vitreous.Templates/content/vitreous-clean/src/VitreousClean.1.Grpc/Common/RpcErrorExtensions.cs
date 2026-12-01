using Google.Protobuf.WellKnownTypes;
using Google.Rpc;
using Grpc.Core;
using Vitreous;

namespace VitreousClean._1.Grpc.Common;

/// <summary>
/// Turns a failed <see cref="Result"/> into the error a gRPC client receives. Handlers know nothing
/// about gRPC: they return an <see cref="Error"/>, and its code picks the status code here.
/// </summary>
public static class RpcErrorExtensions
{
    /// <summary>
    /// Creates the <see cref="RpcException"/> to throw for <paramref name="error"/>. It uses the gRPC
    /// rich error model: a validation error lists its failures as field violations
    /// (<see cref="BadRequest"/>), which travel in the <c>grpc-status-details-bin</c> trailer. A client
    /// reads them with <c>exception.GetRpcStatus()?.GetDetail&lt;BadRequest&gt;()</c>.
    /// </summary>
    public static RpcException ToRpcException(this Error error)
    {
        var code = error.Code switch
        {
            "VALIDATION"   => Code.InvalidArgument,
            "NOT_FOUND"    => Code.NotFound,
            "UNAUTHORIZED" => Code.Unauthenticated,
            // The state of the resource doesn't allow it, such as an order that ships once.
            // For a concurrency conflict, which a client may retry, Aborted fits better.
            "CONFLICT"     => Code.FailedPrecondition,
            _              => Code.Internal,
        };

        var status = new Google.Rpc.Status { Code = (int)code, Message = error.Message };

        // Validation errors carry their messages per property: each one becomes a field violation.
        if (error.Extensions?.GetValueOrDefault("failures") is IReadOnlyDictionary<string, string[]> failures)
        {
            var badRequest = new BadRequest();
            foreach (var (property, messages) in failures)
            {
                foreach (var message in messages)
                    badRequest.FieldViolations.Add(new BadRequest.Types.FieldViolation { Field = property, Description = message });
            }

            status.Details.Add(Any.Pack(badRequest));
        }

        return status.ToRpcException();
    }
}
