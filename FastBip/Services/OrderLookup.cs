using System.Security.Cryptography;

namespace FastBip.Services;

/// <summary>
/// The QR code on a table or counter is permanent: it names the store, not one
/// order. The customer types the order number in and gets the live order of that
/// number at the store. Completed and cancelled numbers are hidden on purpose,
/// because a number is free again as soon as its order is collected.
/// </summary>
public static class OrderLookup
{
    // FastBip digital numbers live in their own range. Physical Bippers use
    // 1–20, so 101–130 can never collide with them on a ticket or in the kitchen.
    public const int MinOrderNumber = 101;
    public const int MaxOrderNumber = 130;

    // Older tickets and active orders may still carry the previous 1–30 range.
    public const int LegacyMinOrderNumber = 1;
    public const int LegacyMaxOrderNumber = 30;

    /// <summary>
    /// " 105 " becomes "105". A number is valid when it is in 101–130 (new
    /// FastBip range) or 1–30 (legacy range). Anything else becomes null.
    /// </summary>
    public static string? NormalizeOrderNumber(string? raw)
    {
        var text = raw?.Trim();

        if (string.IsNullOrEmpty(text) || !int.TryParse(text, out var number))
            return null;

        var inNewRange = number >= MinOrderNumber && number <= MaxOrderNumber;
        var inLegacyRange = number >= LegacyMinOrderNumber && number <= LegacyMaxOrderNumber;

        return inNewRange || inLegacyRange
            ? number.ToString()
            : null;
    }

    /// <summary>
    /// Opaque key handed to the permanent-QR page as `?key=` so that page can
    /// acknowledge the ready alerts of this order without learning the full
    /// customer token.
    /// </summary>
    public static string PublicKey(Guid orderId, string customerToken)
    {
        var bytes = SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes($"order-key:{orderId}:{customerToken}"));

        var urlSafe = Convert.ToBase64String(bytes)
            .Replace("+", "-")
            .Replace("/", "_")
            .TrimEnd('=');

        return urlSafe[..22];
    }

    /// <summary>A URL-safe random token for the per-order customer link.</summary>
    public static string GenerateSecureToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(32);

        return Convert.ToBase64String(bytes)
            .Replace("+", "-")
            .Replace("/", "_")
            .TrimEnd('=');
    }
}
