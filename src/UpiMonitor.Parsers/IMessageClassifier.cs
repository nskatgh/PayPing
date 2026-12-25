using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Parsers;

public interface IMessageClassifier
{
    MessageClassification Classify(EmailMessage message);
}
