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
    public const int MinOrderNumber = 1;
    public const int MaxOrderNumber = 30;

    /// <summary>
    /// " 7 " and "07" become "7". Anything outside 1–30, or not a whole number,
    /// becomes null.
    /// </summary>
    public static string? NormalizeOrderNumber(string? raw)
    {
        var text = raw?.Trim();

        if (string.IsNullOrEmpty(text) || !int.TryParse(text, out var number))
            return null;

        return number >= MinOrderNumber && number <= MaxOrderNumber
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
