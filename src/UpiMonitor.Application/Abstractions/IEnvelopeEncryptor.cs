namespace UpiMonitor.Application.Abstractions;

public interface IEnvelopeEncryptor
{
    string KeyVersion { get; }

    byte[] Encrypt(string plaintext);

    string Decrypt(byte[] payload, string keyVersion);
}
