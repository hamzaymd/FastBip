namespace FastBip.Services.WebPush;

/// <summary>
/// base64url without padding, the encoding every Web Push key, signature and
/// body uses.
/// </summary>
internal static class Base64Url
{
    public static string Encode(ReadOnlySpan<byte> bytes) =>
        Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

    public static byte[] Decode(string value)
    {
        var text = value.Trim().Replace('-', '+').Replace('_', '/');

        text = (text.Length % 4) switch
        {
            2 => text + "==",
            3 => text + "=",
            _ => text
        };

        return Convert.FromBase64String(text);
    }
}
