using Grpc.Core;
using Vitreous;

namespace VitreousGrpc._1.Common;

/// <summary>
/// Reads the values that protobuf can only carry as text. A malformed one is a validation error
/// on its field, which the client receives like any other invalid input.
/// </summary>
public static class RpcInput
{
    /// <summary>Reads an id. Protobuf has no Guid type.</summary>
    /// <exception cref="RpcException">InvalidArgument, with a field violation for <paramref name="field"/>.</exception>
    public static Guid ParseId(string id, string field = "Id") =>
        Guid.TryParse(id, out var parsed) ? parsed : throw Invalid(field, $"'{id}' is not a valid id.");

    private static RpcException Invalid(string field, string message) =>
        Error.Validation(message, new Dictionary<string, string[]> { [field] = [message] }).ToRpcException();
}
