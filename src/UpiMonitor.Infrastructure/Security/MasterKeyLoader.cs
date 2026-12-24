using Microsoft.Extensions.Options;
using UpiMonitor.Application.Common.Options;

namespace UpiMonitor.Infrastructure.Security;

internal sealed class MasterKeyLoader
{
    private readonly TokenEncryptionOptions _options;
    private readonly object _gate = new();
    private byte[]? _key;

    public MasterKeyLoader(IOptions<TokenEncryptionOptions> options)
    {
        _options = options.Value;
    }

    public string KeyVersion => string.IsNullOrWhiteSpace(_options.KeyVersion) ? "v1" : _options.KeyVersion.Trim();

    public byte[] GetMasterKey()
    {
        lock (_gate)
        {
            _key ??= LoadKey();
            return _key;
        }
    }

    private byte[] LoadKey()
    {
        if (!string.IsNullOrWhiteSpace(_options.MasterKeyPath))
        {
            var path = _options.MasterKeyPath.Trim();
            if (!File.Exists(path))
            {
                throw new InvalidOperationException("Token encryption master key file was not found.");
            }

            return DecodeKeyMaterial(File.ReadAllBytes(path));
        }

        if (!string.IsNullOrWhiteSpace(_options.MasterKey))
        {
            return DecodeKeyMaterial(Convert.FromBase64String(_options.MasterKey.Trim()));
        }

        throw new InvalidOperationException("Token encryption master key is not configured.");
    }

    private static byte[] DecodeKeyMaterial(byte[] material)
    {
        if (material.Length == 32)
        {
            return material;
        }

        var text = System.Text.Encoding.UTF8.GetString(material).Trim();
        try
        {
            var decoded = Convert.FromBase64String(text);
            if (decoded.Length == 32)
            {
                return decoded;
            }
        }
        catch (FormatException)
        {
            // Fall through to the length error below.
        }

        throw new InvalidOperationException("Token encryption master key must be 32 bytes.");
    }
}
