using System.Security.Cryptography;

namespace FastBip.Services.WebPush;

/// <summary>
/// Generates the VAPID key pair in the form every push library expects:
/// base64url of the uncompressed public point and of the 32-byte private scalar.
/// </summary>
public static class VapidKeyGenerator
{
    public static (string PublicKey, string PrivateKey) Generate()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var parameters = key.ExportParameters(true);

        var point = new byte[65];
        point[0] = 0x04;
        parameters.Q.X!.CopyTo(point, 1 + (32 - parameters.Q.X!.Length));
        parameters.Q.Y!.CopyTo(point, 33 + (32 - parameters.Q.Y!.Length));

        return (Base64Url.Encode(point), Base64Url.Encode(parameters.D!));
    }
}
