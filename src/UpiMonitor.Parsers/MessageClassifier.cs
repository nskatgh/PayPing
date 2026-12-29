using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Parsers;

public sealed class MessageClassifier : IMessageClassifier
{
    private static readonly string[] CandidateKeywords =
    [
        "upi",
        "vpa",
        "debit",
        "credit",
        "debited",
        "credited",
        "refund",
        "reversal",
        "reversed",
        "failed",
        "deposited",
        "withdrawn",
        "spent"
    ];

    private readonly IParserRegistry _registry;

    public MessageClassifier(IParserRegistry registry)
    {
        _registry = registry;
    }

    public MessageClassification Classify(EmailMessage message)
    {
        var supportedBank = _registry.Parsers.Any(parser => EmailAddress.DomainMatches(message.From, parser.SenderDomains));
        if (!supportedBank)
        {
            return MessageClassification.NonTransaction;
        }

        var text = EmailTextNormalizer.Normalize(message.Subject, message.BodyText);
        if (CandidateKeywords.Any(keyword => text.Contains(keyword, StringComparison.OrdinalIgnoreCase)))
        {
            return MessageClassification.Transaction;
        }

        return MessageClassification.Unknown;
    }
}
