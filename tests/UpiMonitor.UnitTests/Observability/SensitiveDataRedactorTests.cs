using UpiMonitor.Infrastructure.Observability;

namespace UpiMonitor.UnitTests.Observability;

public sealed class SensitiveDataRedactorTests
{
    [Theory]
    [InlineData("Authorization")]
    [InlineData("refresh_token")]
    [InlineData("client_secret")]
    [InlineData("password")]
    public void IsSensitiveKey_returns_true_for_secret_keys(string key)
    {
        Assert.True(SensitiveDataRedactor.IsSensitiveKey(key));
    }

    [Fact]
    public void IsSensitiveKey_returns_false_for_safe_keys()
    {
        Assert.False(SensitiveDataRedactor.IsSensitiveKey("CorrelationId"));
    }

    [Fact]
    public void RedactHeaderValue_hides_authorization_header()
    {
        var redacted = SensitiveDataRedactor.RedactHeaderValue("Authorization", "Bearer abc.def.ghi");

        Assert.Equal(SensitiveDataRedactor.RedactedValue, redacted);
    }

    [Fact]
    public void RedactText_hides_bearer_tokens_and_upi_ids()
    {
        var redacted = SensitiveDataRedactor.RedactText("Authorization Bearer abc.def.ghi for user@oksbi");

        Assert.DoesNotContain("abc.def.ghi", redacted, StringComparison.Ordinal);
        Assert.DoesNotContain("user@oksbi", redacted, StringComparison.Ordinal);
        Assert.Contains(SensitiveDataRedactor.RedactedValue, redacted, StringComparison.Ordinal);
    }
}
