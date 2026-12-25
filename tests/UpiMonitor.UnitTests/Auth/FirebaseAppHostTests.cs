using Microsoft.Extensions.Logging.Abstractions;
using UpiMonitor.Infrastructure.Firebase;

namespace UpiMonitor.UnitTests.Auth;

public sealed class FirebaseAppHostTests
{
    [Fact]
    public void GetAuth_starts_when_application_default_credentials_are_missing()
    {
        var host = new FirebaseAppHost(NullLogger<FirebaseAppHost>.Instance);

        var auth = host.GetAuth("cimmple-upi-monitor");

        Assert.NotNull(auth);
    }
}
