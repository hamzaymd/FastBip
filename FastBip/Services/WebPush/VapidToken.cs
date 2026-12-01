using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace FastBip.Services.WebPush;

/// <summary>
/// Builds the VAPID JWT (RFC 8292) that authorizes a push request. The token is
/// scoped to the push service's origin and must not be refreshed more often than
/// once an hour, which is why the sender caches one per audience.
/// </summary>
internal static class VapidToken
{
    /// <summary>Longest lifetime push services accept for a VAPID token.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(12);

    public static string Create(string subject, ECDsa signingKey, string audience, DateTimeOffset now)
    {
        var header = Base64Url.Encode(Encoding.ASCII.GetBytes("{\"typ\":\"JWT\",\"alg\":\"ES256\"}"));
        var payload = Base64Url.Encode(JsonSerializer.SerializeToUtf8Bytes(new
        {
            aud = audience,
            exp = now.Add(Lifetime).ToUnixTimeSeconds(),
            sub = subject
        }));

        var signingInput = $"{header}.{payload}";

        // JWT ES256 signatures are the raw r||s pair, not a DER sequence.
        var signature = signingKey.SignData(
            Encoding.ASCII.GetBytes(signingInput),
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation);

        return $"{signingInput}.{Base64Url.Encode(signature)}";
    }
}
