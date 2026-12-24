using System.Security.Cryptography;
using System.Text;
using UpiMonitor.Application.Abstractions;

namespace UpiMonitor.Infrastructure.Security;

internal sealed class AesGcmEnvelopeEncryptor : IEnvelopeEncryptor
{
    private const byte FormatVersion = 1;
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private const int DekSize = 32;

    private readonly MasterKeyLoader _masterKeyLoader;

    public AesGcmEnvelopeEncryptor(MasterKeyLoader masterKeyLoader)
    {
        _masterKeyLoader = masterKeyLoader;
    }

    public string KeyVersion => _masterKeyLoader.KeyVersion;

    public byte[] Encrypt(string plaintext)
    {
        ArgumentException.ThrowIfNullOrEmpty(plaintext);

        var dek = RandomNumberGenerator.GetBytes(DekSize);
        var payloadNonce = RandomNumberGenerator.GetBytes(NonceSize);
        var wrapNonce = RandomNumberGenerator.GetBytes(NonceSize);
        var plaintextBytes = Encoding.UTF8.GetBytes(plaintext);
        var ciphertext = new byte[plaintextBytes.Length];
        var payloadTag = new byte[TagSize];
        var wrappedDek = new byte[DekSize];
        var wrapTag = new byte[TagSize];

        using (var payloadAes = new AesGcm(dek, TagSize))
        {
            payloadAes.Encrypt(payloadNonce, plaintextBytes, ciphertext, payloadTag);
        }

        using (var wrapAes = new AesGcm(_masterKeyLoader.GetMasterKey(), TagSize))
        {
            wrapAes.Encrypt(wrapNonce, dek, wrappedDek, wrapTag);
        }

        CryptographicOperations.ZeroMemory(dek);
        CryptographicOperations.ZeroMemory(plaintextBytes);

        var output = new byte[1 + NonceSize + DekSize + TagSize + NonceSize + ciphertext.Length + TagSize];
        var offset = 0;
        output[offset++] = FormatVersion;
        Buffer.BlockCopy(wrapNonce, 0, output, offset, NonceSize);
        offset += NonceSize;
        Buffer.BlockCopy(wrappedDek, 0, output, offset, DekSize);
        offset += DekSize;
        Buffer.BlockCopy(wrapTag, 0, output, offset, TagSize);
        offset += TagSize;
        Buffer.BlockCopy(payloadNonce, 0, output, offset, NonceSize);
        offset += NonceSize;
        Buffer.BlockCopy(ciphertext, 0, output, offset, ciphertext.Length);
        offset += ciphertext.Length;
        Buffer.BlockCopy(payloadTag, 0, output, offset, TagSize);
        return output;
    }

    public string Decrypt(byte[] payload, string keyVersion)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (!string.Equals(keyVersion, KeyVersion, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Encrypted payload key version does not match the current master key.");
        }

        var minimumLength = 1 + NonceSize + DekSize + TagSize + NonceSize + TagSize;
        if (payload.Length < minimumLength || payload[0] != FormatVersion)
        {
            throw new InvalidOperationException("Encrypted payload is invalid.");
        }

        var offset = 1;
        var wrapNonce = payload.AsSpan(offset, NonceSize);
        offset += NonceSize;
        var wrappedDek = payload.AsSpan(offset, DekSize);
        offset += DekSize;
        var wrapTag = payload.AsSpan(offset, TagSize);
        offset += TagSize;
        var payloadNonce = payload.AsSpan(offset, NonceSize);
        offset += NonceSize;
        var ciphertextLength = payload.Length - offset - TagSize;
        var ciphertext = payload.AsSpan(offset, ciphertextLength);
        offset += ciphertextLength;
        var payloadTag = payload.AsSpan(offset, TagSize);

        var dek = new byte[DekSize];
        var plaintextBytes = new byte[ciphertextLength];
        try
        {
            using (var wrapAes = new AesGcm(_masterKeyLoader.GetMasterKey(), TagSize))
            {
                wrapAes.Decrypt(wrapNonce, wrappedDek, wrapTag, dek);
            }

            using (var payloadAes = new AesGcm(dek, TagSize))
            {
                payloadAes.Decrypt(payloadNonce, ciphertext, payloadTag, plaintextBytes);
            }

            return Encoding.UTF8.GetString(plaintextBytes);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(dek);
            CryptographicOperations.ZeroMemory(plaintextBytes);
        }
    }
}
