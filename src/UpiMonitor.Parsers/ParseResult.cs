using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Parsers;

public sealed record ParseResult(
    MessageClassification Classification,
    IReadOnlyList<ParsedTransactionEvent> Events,
    IReadOnlyList<string> Warnings,
    ParseConfidence Confidence,
    string ParserName,
    string ParserVersion,
    bool RequiresReview,
    bool Unsupported);
