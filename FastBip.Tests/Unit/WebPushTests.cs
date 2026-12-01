using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FastBip.Services.WebPush;
using Xunit;

namespace FastBip.Tests.Unit;

/// <summary>
/// The push payload must match RFC 8291 byte for byte: Apple's push service
/// rejects anything else, and a wrong-but-plausible encryption would only show
/// up as silent failures on real iPhones.
/// </summary>
public class WebPushTests
{
    // RFC 8291 §5, "Push Message Encryption Example".
    private const string RfcPlaintext = "When I grow up, I want to be a watermelon";

    private const string RfcBody =
        "DGv6ra1nlYgDCS1FRnbzlwAAEABBBP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS" +
        "6TlzAC8wEqKK6PBru3jl7A_yl95bQpu6cVPTpK4Mqgkf1CXztLVBSt2Ks3oZwbuwXPXLWyouBWLVWGNWQexSgSxsj_Qulcy4a-fN";

    private const string RfcAuthSecret = "BTBZMqHH6r4Tts7J_aSIgg";
    private const string RfcSalt = "DGv6ra1nlYgDCS1FRnbzlw";
    private const string RfcSenderPrivate = "yfWPiYE-n46HLnH0KqZOF1fJJU3MYrct3AELtAQ-oRw";
    private const string RfcSenderPublic =
        "BP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A8";
    private const string RfcReceiverPrivate = "q1dXpw3UpT5VOmu_cf_v6ih07Aems3njxI-JWgLcM94";
    private const string RfcReceiverPublic =
        "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";

    [Fact]
    public void Encrypt_MatchesTheRfc8291TestVector()
    {
        using var sender = CreateEcdh(RfcSenderPrivate, RfcSenderPublic);

        var body = WebPushMessageEncryption.Encrypt(
            Encoding.ASCII.GetBytes(RfcPlaintext),
            Base64Url.Decode(RfcReceiverPublic),
            Base64Url.Decode(RfcAuthSecret),
            Base64Url.Decode(RfcSalt),
            sender);

        Assert.Equal(RfcBody, Base64Url.Encode(body));
    }

    [Fact]
    public void Encrypt_ProducesSomethingTheBrowserSideDecrypts()
    {
        using var receiver = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        using var sender = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var authSecret = RandomNumberGenerator.GetBytes(16);
        var payload = "{\"title\":\"Order #12 is ready\",\"body\":\"Café — pick it up\",\"url\":\"/order/abc\"}";

        var body = WebPushMessageEncryption.Encrypt(
            Encoding.UTF8.GetBytes(payload),
            WebPushMessageEncryption.ExportPublicKey(receiver),
            authSecret,
            RandomNumberGenerator.GetBytes(16),
            sender);

        Assert.Equal(payload, Decrypt(body, receiver, authSecret));
    }

    [Fact]
    public async Task Sender_PostsAnAes128GcmRequestThatADeviceCanDecrypt()
    {
        using var receiver = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var authSecret = RandomNumberGenerator.GetBytes(16);
        var (vapidPublicKey, vapidPrivateKey) = VapidKeyGenerator.Generate();

        string? method = null;
        string? targetUrl = null;
        string? contentEncoding = null;
        string? ttl = null;
        string? urgency = null;
        string? authorization = null;
        byte[]? body = null;

        using var http = new HttpClient(new StubHandler(async request =>
        {
            method = request.Method.Method;
            targetUrl = request.RequestUri?.ToString();
            contentEncoding = string.Join(",", request.Content!.Headers.ContentEncoding);
            ttl = Header(request, "TTL");
            urgency = Header(request, "Urgency");
            authorization = Header(request, "Authorization");
            body = await request.Content.ReadAsByteArrayAsync();

            return new HttpResponseMessage(HttpStatusCode.Created);
        }));

        using var sender = new WebPushSender(
            http,
            vapidPublicKey,
            vapidPrivateKey,
            "https://orders.example.com");

        var payload = "{\"title\":\"Order #12 is ready\"}";
        var result = await sender.SendAsync(
            "https://fcm.googleapis.com/fcm/send/abc123",
            Base64Url.Encode(WebPushMessageEncryption.ExportPublicKey(receiver)),
            Base64Url.Encode(authSecret),
            payload);

        Assert.True(result.Success);
        Assert.Equal("POST", method);
        Assert.Equal("https://fcm.googleapis.com/fcm/send/abc123", targetUrl);
        Assert.Equal("aes128gcm", contentEncoding);
        Assert.Equal("300", ttl);
        Assert.Equal("high", urgency);
        Assert.StartsWith($"vapid t=", authorization);
        Assert.EndsWith($",k={vapidPublicKey}", authorization);
        Assert.Equal(payload, Decrypt(body!, receiver, authSecret));
    }

    [Fact]
    public async Task Sender_TreatsAnUnusableSubscriptionAsGone()
    {
        var (vapidPublicKey, vapidPrivateKey) = VapidKeyGenerator.Generate();

        using var http = new HttpClient(new StubHandler(_ =>
            throw new InvalidOperationException("no request should be sent")));

        using var sender = new WebPushSender(
            http,
            vapidPublicKey,
            vapidPrivateKey,
            "https://orders.example.com");

        // Not https: a forged or corrupt subscription, never a push service.
        var result = await sender.SendAsync("http://example.com/push", "abc", "def", "{}");
        Assert.True(result.SubscriptionGone);

        // Keys that are not a P-256 point plus a 32-byte secret.
        var garbage = await sender.SendAsync("https://push.example.net/x", "AAAA", "AAAA", "{}");
        Assert.True(garbage.SubscriptionGone);
    }

    [Fact]
    public void VapidToken_SignsItsAudienceWithTheConfiguredKey()
    {
        var (publicKey, privateKey) = VapidKeyGenerator.Generate();
        using var key = CreateEcdsa(privateKey, publicKey);

        var token = VapidToken.Create(
            "https://orders.example.com",
            key,
            "https://fcm.googleapis.com",
            DateTimeOffset.FromUnixTimeSeconds(1_700_000_000));

        var parts = token.Split('.');
        Assert.Equal(3, parts.Length);

        var claims = JsonDocument.Parse(Base64Url.Decode(parts[1])).RootElement;
        Assert.Equal("https://fcm.googleapis.com", claims.GetProperty("aud").GetString());
        Assert.Equal("https://orders.example.com", claims.GetProperty("sub").GetString());
        Assert.Equal(1_700_043_200, claims.GetProperty("exp").GetInt64());

        var signature = Base64Url.Decode(parts[2]);
        Assert.Equal(64, signature.Length);
        Assert.True(key.VerifyData(
            Encoding.ASCII.GetBytes($"{parts[0]}.{parts[1]}"),
            signature,
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
    }

    private static string? Header(HttpRequestMessage request, string name) =>
        request.Headers.TryGetValues(name, out var values) ? values.Single() : null;

    private static ECDiffieHellman CreateEcdh(string privateKey, string publicKey)
    {
        var secret = Base64Url.Decode(privateKey);
        var point = Base64Url.Decode(publicKey);

        return ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            D = secret,
            Q = new ECPoint
            {
                X = point[1..33],
                Y = point[33..65]
            }
        });
    }

    private static ECDsa CreateEcdsa(string privateKey, string publicKey)
    {
        var secret = Base64Url.Decode(privateKey);
        var point = Base64Url.Decode(publicKey);

        return ECDsa.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            D = secret,
            Q = new ECPoint
            {
                X = point[1..33],
                Y = point[33..65]
            }
        });
    }

    /// <summary>The receiving side, written the way a browser decrypts the body.</summary>
    private static string Decrypt(byte[] body, ECDiffieHellman receiver, byte[] authSecret)
    {
        var salt = body[..16];
        int keyLength = body[20];
        var senderPublicKey = body[21..(21 + keyLength)];
        var receiverPublicKey = WebPushMessageEncryption.ExportPublicKey(receiver);

        using var senderKey = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint
            {
                X = senderPublicKey[1..33],
                Y = senderPublicKey[33..65]
            }
        });

        var sharedSecret = receiver.DeriveRawSecretAgreement(senderKey.PublicKey);
        var prkKey = Hmac(authSecret, sharedSecret);
        var ikm = Hmac(
            prkKey,
            Encoding.ASCII.GetBytes("WebPush: info"),
            [0x00],
            receiverPublicKey,
            senderPublicKey,
            [0x01]);
        var prk = Hmac(salt, ikm);
        var cek = Hmac(prk, Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm"), [0x00], [0x01])[..16];
        var nonce = Hmac(prk, Encoding.ASCII.GetBytes("Content-Encoding: nonce"), [0x00], [0x01])[..12];

        var ciphertext = body[(21 + keyLength)..];
        var plaintext = new byte[ciphertext.Length - 16];

        using (var aes = new AesGcm(cek, 16))
        {
            aes.Decrypt(nonce, ciphertext[..^16], ciphertext[^16..], plaintext);
        }

        Assert.Equal(0x02, plaintext[^1]);

        return Encoding.UTF8.GetString(plaintext[..^1]);
    }

    private static byte[] Hmac(byte[] key, params byte[][] parts)
    {
        using var hmac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, key);

        foreach (var part in parts)
        {
            hmac.AppendData(part);
        }

        return hmac.GetHashAndReset();
    }

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) => respond(request);
    }
}
