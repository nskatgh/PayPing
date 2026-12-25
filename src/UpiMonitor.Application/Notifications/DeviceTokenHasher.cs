using System.Security.Cryptography;
using System.Text;

namespace UpiMonitor.Application.Notifications;

public static class DeviceTokenHasher
{
    public static string Hash(string token)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token.Trim())));
    }
}
