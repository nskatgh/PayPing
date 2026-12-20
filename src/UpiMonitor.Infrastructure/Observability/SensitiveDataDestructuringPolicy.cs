using Serilog.Core;
using Serilog.Events;

namespace UpiMonitor.Infrastructure.Observability;

public sealed class SensitiveDataDestructuringPolicy : IDestructuringPolicy
{
    public bool TryDestructure(object value, ILogEventPropertyValueFactory propertyValueFactory, out LogEventPropertyValue result)
    {
        if (value is string text)
        {
            var redacted = SensitiveDataRedactor.RedactText(text);
            if (!string.Equals(text, redacted, StringComparison.Ordinal))
            {
                result = new ScalarValue(redacted);
                return true;
            }
        }

        result = null!;
        return false;
    }
}
