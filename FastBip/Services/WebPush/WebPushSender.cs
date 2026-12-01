
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;

namespace FastBip.Services.WebPush;

/// <summary>Outcome of one delivery attempt to one browser.</summary>
public readonly record struct WebPushSendResult(
    bool Success,
    HttpStatusCode Status,
    string? Error,
    bool Transient)
{
    public bool SubscriptionGone =>
        Status is HttpStatusCode.NotFound or HttpStatusCode.Gone;

    public static WebPushSendResult Ok() =>
        new(true, HttpStatusCode.OK, null, false);

    public static WebPushSendResult Gone(string error) =>
        new(false, HttpStatusCode.Gone, error, false);

    public static WebPushSendResult Rejected(HttpStatusCode status, string error) =>
        new(
            false,
            status,
            error,
            status is HttpStatusCode.TooManyRequests || (int)status >= 500);

    public static WebPushSendResult Retry(string error) =>
        new(false, HttpStatusCode.ServiceUnavailable, error, true);
}

/// <summary>
/// Sends Web Push messages using RFC 8291 encryption and VAPID authorization.
/// </summary>
public sealed class WebPushSender : IDisposable
{
    public const int DefaultTtlSeconds = 300;

    /// <summary>
    /// Maximum plaintext for one RFC 8188 record:
    /// 4096 - 16-byte authentication tag - 1-byte delimiter.
    /// </summary>
    public const int MaxPayloadBytes = 4079;

    private static readonly TimeSpan TokenReuseLifetime =
        TimeSpan.FromHours(1);

    private readonly HttpClient _http;
    private readonly ECDsa _signingKey;
    private readonly string _publicKey;
    private readonly string _subject;

    private readonly Dictionary<string, (string Token, DateTimeOffset ExpiresAt)>
        _tokens = new();

    private readonly object _tokenLock = new();

    public WebPushSender(
        HttpClient http,
        string publicKey,
        string privateKey,
        string subject)
    {
        ArgumentNullException.ThrowIfNull(http);

        _http = http;
        _publicKey = publicKey;
        _subject = subject;

        var point = Base64Url.Decode(publicKey);
        var secret = Base64Url.Decode(privateKey);

        if (point.Length != 65 || point[0] != 0x04)
        {
            throw new ArgumentException(
                "WebPush:PublicKey must be the base64url of an uncompressed P-256 point.",
                nameof(publicKey));
        }

        if (secret.Length != 32)
        {
            throw new ArgumentException(
                "WebPush:PrivateKey must be the base64url of a P-256 private scalar.",
                nameof(privateKey));
        }

        _signingKey = ECDsa.Create(new ECParameters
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

    private static bool IsAllowedPushEndpoint(Uri uri)
    {
        if (!uri.IsDefaultPort ||
            !string.IsNullOrEmpty(uri.UserInfo) ||
            !string.IsNullOrEmpty(uri.Fragment))
        {
            return false;
        }

        var host = uri.Host.ToLowerInvariant();

        return host == "fcm.googleapis.com"
            || host == "updates.push.services.mozilla.com"
            || host.EndsWith(".push.apple.com", StringComparison.Ordinal)
            || host.EndsWith(".notify.windows.com", StringComparison.Ordinal);
    }

    /// <summary>
    /// Validates a browser subscription before it is stored or used.
    /// </summary>
    public static bool IsValidSubscription(
        string endpoint,
        string p256dh,
        string auth)
    {
        if (string.IsNullOrWhiteSpace(endpoint) ||
            endpoint.Length > 4096 ||
            !Uri.TryCreate(endpoint, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttps ||
            !IsAllowedPushEndpoint(uri))
        {
            return false;
        }

        try
        {
            var userAgentKey = Base64Url.Decode(p256dh);
            var authSecret = Base64Url.Decode(auth);

            if (userAgentKey.Length != 65 ||
                userAgentKey[0] != 0x04 ||
                authSecret.Length != 16)
            {
                return false;
            }

            // Importing the point verifies that it is a valid P-256 public key.
            using var ecdh = ECDiffieHellman.Create();

            ecdh.ImportParameters(new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                Q = new ECPoint
                {
                    X = userAgentKey[1..33],
                    Y = userAgentKey[33..65]
                }
            });

            return true;
        }
        catch (Exception exception) when (
            exception is FormatException
                or CryptographicException
                or ArgumentException)
        {
            return false;
        }
    }

    public async Task<WebPushSendResult> SendAsync(
        string endpoint,
        string p256dh,
        string auth,
        string payload,
        int ttlSeconds = DefaultTtlSeconds,
        CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !IsAllowedPushEndpoint(uri))
        {
            return WebPushSendResult.Gone(
                "The push endpoint is not a supported browser push service.");
        }

        byte[] userAgentKey;
        byte[] authSecret;

        try
        {
            userAgentKey = Base64Url.Decode(p256dh);
            authSecret = Base64Url.Decode(auth);
        }
        catch (FormatException)
        {
            return WebPushSendResult.Gone(
                "The subscription keys are not valid base64url.");
        }

        if (userAgentKey.Length != 65 ||
            userAgentKey[0] != 0x04 ||
            authSecret.Length != 16)
        {
            return WebPushSendResult.Gone(
                "The subscription keys are not a P-256 point plus a 16-byte auth secret.");
        }

        // Validate the P-256 point before attempting encryption.
        try
        {
            using var validation = ECDiffieHellman.Create();

            validation.ImportParameters(new ECParameters
            {
                Curve = ECCurve.NamedCurves.nistP256,
                Q = new ECPoint
                {
                    X = userAgentKey[1..33],
                    Y = userAgentKey[33..65]
                }
            });
        }
        catch (Exception exception) when (
            exception is CryptographicException or ArgumentException)
        {
            return WebPushSendResult.Gone(
                "The subscription contains an invalid P-256 public key.");
        }

        // This implementation sends one RFC 8188 record.
        var payloadBytes = Encoding.UTF8.GetByteCount(payload);

        if (payloadBytes > MaxPayloadBytes)
        {
            return WebPushSendResult.Rejected(
                HttpStatusCode.RequestEntityTooLarge,
                $"Push payload is {payloadBytes} bytes; maximum is {MaxPayloadBytes} bytes.");
        }

        byte[] body;

        try
        {
            using var ephemeral =
                ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);

            body = WebPushMessageEncryption.Encrypt(
                Encoding.UTF8.GetBytes(payload),
                userAgentKey,
                authSecret,
                RandomNumberGenerator.GetBytes(16),
                ephemeral);
        }
        catch (CryptographicException exception)
        {
            return WebPushSendResult.Gone(
                $"This subscription cannot be encrypted to: {exception.Message}");
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, uri)
        {
            Content = new ByteArrayContent(body)
        };

        request.Content.Headers.ContentType =
            new MediaTypeHeaderValue("application/octet-stream");

        request.Content.Headers.ContentEncoding.Add("aes128gcm");

        request.Headers.TryAddWithoutValidation(
            "TTL",
            ttlSeconds.ToString(CultureInfo.InvariantCulture));

        request.Headers.TryAddWithoutValidation("Urgency", "high");

        request.Headers.TryAddWithoutValidation(
            "Authorization",
            $"vapid t={GetToken(uri)},k={_publicKey}");

        try
        {
            using var response = await _http.SendAsync(
                request,
                cancellationToken).ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
                return WebPushSendResult.Ok();

            var detail = await response.Content
                .ReadAsStringAsync(cancellationToken)
                .ConfigureAwait(false);

            return WebPushSendResult.Rejected(
                response.StatusCode,
                $"HTTP {(int)response.StatusCode} ({response.StatusCode}){Format(detail)}");
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is HttpRequestException or TaskCanceledException)
        {
            return WebPushSendResult.Retry(exception.Message);
        }
    }

    private string GetToken(Uri endpoint)
    {
        var audience = $"{endpoint.Scheme}://{endpoint.Authority}";
        var now = DateTimeOffset.UtcNow;

        lock (_tokenLock)
        {
            if (_tokens.TryGetValue(audience, out var cached) &&
                cached.ExpiresAt > now)
            {
                return cached.Token;
            }

            var token = VapidToken.Create(
                _subject,
                _signingKey,
                audience,
                now);

            _tokens[audience] = (
                token,
                now.Add(TokenReuseLifetime));

            return token;
        }
    }

    private static string Format(string? detail) =>
        string.IsNullOrWhiteSpace(detail)
            ? string.Empty
            : $": {Shorten(detail.Trim(), 200)}";

    private static string Shorten(string value, int length) =>
        value.Length <= length
            ? value
            : value[..length] + "…";

    public void Dispose() => _signingKey.Dispose();
}
