using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using UpiMonitor.Application.Common.Options;
using UpiMonitor.Infrastructure.Security;

namespace UpiMonitor.UnitTests.Security;

public sealed class AesGcmEnvelopeEncryptorTests
{
    [Fact]
    public void Encrypt_then_decrypt_round_trips()
    {
        var encryptor = CreateEncryptor();

        var payload = encryptor.Encrypt("refresh-token-value");
        var decrypted = encryptor.Decrypt(payload, encryptor.KeyVersion);

        Assert.Equal("refresh-token-value", decrypted);
        Assert.DoesNotContain("refresh-token-value", Convert.ToBase64String(payload), StringComparison.Ordinal);
    }

    [Fact]
    public void Encrypt_produces_different_payloads_for_same_plaintext()
    {
        var encryptor = CreateEncryptor();

        var first = encryptor.Encrypt("refresh-token-value");
        var second = encryptor.Encrypt("refresh-token-value");

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void Decrypt_fails_when_key_version_does_not_match()
    {
        var encryptor = CreateEncryptor();
        var payload = encryptor.Encrypt("refresh-token-value");

        Assert.Throws<InvalidOperationException>(() => encryptor.Decrypt(payload, "v0"));
    }

    private static AesGcmEnvelopeEncryptor CreateEncryptor()
    {
        var options = Options.Create(new TokenEncryptionOptions
        {
            MasterKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            KeyVersion = "v1"
        });
        return new AesGcmEnvelopeEncryptor(new MasterKeyLoader(options));
    }
}
