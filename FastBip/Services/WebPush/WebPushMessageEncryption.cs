using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace FastBip.Services.WebPush;

/// <summary>
/// Encrypts a Web Push payload the way RFC 8291 defines it: a single
/// "aes128gcm" record (RFC 8188) whose header carries the sender's public key.
/// Apple's push service (iOS 16.4+ and macOS Safari) only accepts this content
/// encoding; the older draft "aesgcm" form that the WebPush package emits is
/// rejected, so iOS devices could never receive anything through it.
/// </summary>
internal static class WebPushMessageEncryption
{
    /// <summary>Record size push services are required to accept (RFC 8291 §4).</summary>
    public const int RecordSize = 4096;

    private const int PublicKeyLength = 65;
    private const int SaltLength = 16;
    /// <summary>Browsers send a 16-octet auth secret (RFC 8291 §3.2).</summary>
    private const int AuthSecretLength = 16;
    private const byte LastRecordDelimiter = 0x02;

    /// <summary>
    /// Returns the complete request body: the RFC 8188 header (salt, record
    /// size, key id) followed by the encrypted record.
    /// </summary>
    public static byte[] Encrypt(
        ReadOnlySpan<byte> plaintext,
        byte[] userAgentPublicKey,
        byte[] authSecret,
        byte[] salt,
        ECDiffieHellman senderKey)
    {
        ArgumentNullException.ThrowIfNull(userAgentPublicKey);
        ArgumentNullException.ThrowIfNull(authSecret);
        ArgumentNullException.ThrowIfNull(salt);
        ArgumentNullException.ThrowIfNull(senderKey);

        if (userAgentPublicKey.Length != PublicKeyLength || userAgentPublicKey[0] != 0x04)
        {
            throw new ArgumentException(
                "A subscription public key must be an uncompressed P-256 point.",
                nameof(userAgentPublicKey));
        }

        if (authSecret.Length != AuthSecretLength)
        {
            throw new ArgumentException(
                $"A subscription auth secret must be {AuthSecretLength} bytes.",
                nameof(authSecret));
        }

        if (salt.Length != SaltLength)
        {
            throw new ArgumentException($"The salt must be {SaltLength} bytes.", nameof(salt));
        }

        var senderPublicKey = ExportPublicKey(senderKey);
        var sharedSecret = DeriveSharedSecret(userAgentPublicKey, senderKey);

        byte[]? prkKey = null;
        byte[]? ikm = null;
        byte[]? prk = null;
        byte[]? cek = null;
        byte[]? nonce = null;

        try
        {
            // RFC 8291 §3.3: bind the ECDH secret to the subscription's auth secret.
            prkKey = Hmac(authSecret, sharedSecret);
            ikm = Hmac(
                prkKey,
                Encoding.ASCII.GetBytes("WebPush: info"),
                [0x00],
                userAgentPublicKey,
                senderPublicKey,
                [0x01]);

            // RFC 8188 §2.2: derive the content key and nonce from the salt.
            prk = Hmac(salt, ikm);
            cek = Hmac(prk, Encoding.ASCII.GetBytes("Content-Encoding: aes128gcm"), [0x00], [0x01])[..16];
            nonce = Hmac(prk, Encoding.ASCII.GetBytes("Content-Encoding: nonce"), [0x00], [0x01])[..12];

            // One record, so the padding delimiter marks the end of the message.
            var record = new byte[plaintext.Length + 1];
            plaintext.CopyTo(record);
            record[^1] = LastRecordDelimiter;

            var ciphertext = new byte[record.Length];
            var tag = new byte[16];

            using (var aes = new AesGcm(cek, tag.Length))
            {
                aes.Encrypt(nonce, record, ciphertext, tag);
            }

            var header = new byte[SaltLength + 4 + 1 + PublicKeyLength];
            salt.CopyTo(header, 0);
            BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(SaltLength, 4), RecordSize);
            header[SaltLength + 4] = PublicKeyLength;
            senderPublicKey.CopyTo(header, SaltLength + 5);

            var body = new byte[header.Length + ciphertext.Length + tag.Length];
            header.CopyTo(body, 0);
            ciphertext.CopyTo(body, header.Length);
            tag.CopyTo(body, header.Length + ciphertext.Length);

            return body;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(sharedSecret);
            if (prkKey is not null) CryptographicOperations.ZeroMemory(prkKey);
            if (ikm is not null) CryptographicOperations.ZeroMemory(ikm);
            if (prk is not null) CryptographicOperations.ZeroMemory(prk);
            if (cek is not null) CryptographicOperations.ZeroMemory(cek);
            if (nonce is not null) CryptographicOperations.ZeroMemory(nonce);
        }
    }

    /// <summary>The uncompressed (0x04 || X || Y) form of an EC public key.</summary>
    public static byte[] ExportPublicKey(ECDiffieHellman key)
    {
        var parameters = key.ExportParameters(false);

        return EncodePublicKey(parameters.Q.X, parameters.Q.Y);
    }

    private static byte[] EncodePublicKey(byte[]? x, byte[]? y)
    {
        if (x is null || y is null || x.Length > 32 || y.Length > 32)
        {
            throw new CryptographicException(
                "A Web Push key must be a P-256 public key.");
        }

        var point = new byte[PublicKeyLength];
        point[0] = 0x04;

        // Coordinates may come back without leading zeros.
        x.CopyTo(point, 1 + (32 - x.Length));
        y.CopyTo(point, 1 + 32 + (32 - y.Length));

        return point;
    }

    private static byte[] DeriveSharedSecret(byte[] userAgentPublicKey, ECDiffieHellman senderKey)
    {
        using var userAgentKey = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint
            {
                X = userAgentPublicKey[1..33],
                Y = userAgentPublicKey[33..65]
            }
        });

        return senderKey.DeriveRawSecretAgreement(userAgentKey.PublicKey);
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
}
