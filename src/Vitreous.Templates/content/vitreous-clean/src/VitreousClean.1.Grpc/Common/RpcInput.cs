using System.Globalization;
using Grpc.Core;
using Vitreous;
using VitreousClean._1.Domain.Orders;

namespace VitreousClean._1.Grpc.Common;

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

    /// <summary>Reads an amount such as "49.90", whatever the server's culture. Protobuf has no decimal type.</summary>
    /// <exception cref="RpcException">InvalidArgument, with a field violation for <paramref name="field"/>.</exception>
    public static decimal ParseAmount(string amount, string field) =>
        decimal.TryParse(amount, NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : throw Invalid(field, $"'{amount}' is not an amount, such as 49.90.");

    /// <summary>Reads an optional order status: empty means any.</summary>
    /// <exception cref="RpcException">InvalidArgument, with a field violation for <paramref name="field"/>.</exception>
    public static OrderStatus? ParseStatus(string status, string field = "Status")
    {
        if (status.Length == 0)
            return null;

        return Enum.TryParse<OrderStatus>(status, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : throw Invalid(field, $"'{status}' is not a status. Use one of: {string.Join(", ", Enum.GetNames<OrderStatus>())}.");
    }

    /// <summary>
    /// Formats an amount the way <see cref="ParseAmount"/> reads it, with the two decimals the
    /// domain allows: SQLite doesn't keep the trailing zero of 99.80.
    /// </summary>
    public static string FormatAmount(decimal amount) => amount.ToString("0.00", CultureInfo.InvariantCulture);

    private static RpcException Invalid(string field, string message) =>
        Error.Validation(message, new Dictionary<string, string[]> { [field] = [message] }).ToRpcException();
}
