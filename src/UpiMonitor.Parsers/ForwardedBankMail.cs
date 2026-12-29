using System.Net;
using System.Text.RegularExpressions;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Parsers;

public static partial class ForwardedBankMail
{
    public static EmailMessage? TryRewrite(EmailMessage message, IParserRegistry registry)
    {
        if (registry.Select(message) is not null)
        {
            return null;
        }

        var originalFrom = FindOriginalBankFrom(message.BodyText, registry)
            ?? FindTemplateSender(message, registry);
        if (string.IsNullOrWhiteSpace(originalFrom))
        {
            return null;
        }

        return message with { From = originalFrom };
    }

    private static string? FindOriginalBankFrom(string? body, IParserRegistry registry)
    {
        foreach (var text in CandidateTexts(body))
        {
            foreach (Match match in FromLineRegex().Matches(text))
            {
                var candidate = match.Groups["from"].Value.Trim();
                if (IsSupportedBankSender(candidate, registry))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private static string? FindTemplateSender(EmailMessage message, IParserRegistry registry)
    {
        if (!LooksForwarded(message))
        {
            return null;
        }

        string? matchedFrom = null;
        foreach (var parser in registry.Parsers)
        {
            if (parser.SenderDomains.Count == 0)
            {
                continue;
            }

            var syntheticFrom = "forwarded@" + parser.SenderDomains[0];
            var probe = message with { From = syntheticFrom };
            var result = parser.Parse(probe);
            if (!parser.MatchesBankMarkers(probe)
                || result.Classification != MessageClassification.Transaction
                || result.Events.Count == 0
                || result.RequiresReview
                || result.Unsupported)
            {
                continue;
            }

            if (matchedFrom is not null)
            {
                return null;
            }

            matchedFrom = syntheticFrom;
        }

        return matchedFrom;
    }

    private static bool LooksForwarded(EmailMessage message)
    {
        var subject = message.Subject ?? string.Empty;
        if (subject.StartsWith("fwd:", StringComparison.OrdinalIgnoreCase)
            || subject.StartsWith("fw:", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (var text in CandidateTexts(message.BodyText))
        {
            if (text.Contains("forwarded message", StringComparison.OrdinalIgnoreCase)
                || text.Contains("original message", StringComparison.OrdinalIgnoreCase)
                || text.Contains("begin forwarded", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsSupportedBankSender(string from, IParserRegistry registry)
    {
        return registry.Parsers.Any(parser => EmailAddress.DomainMatches(from, parser.SenderDomains));
    }

    private static IEnumerable<string> CandidateTexts(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            yield break;
        }

        yield return body;
        var decoded = DecodeHtml(body);
        if (!string.Equals(decoded, body, StringComparison.Ordinal))
        {
            yield return decoded;
        }
    }

    private static string DecodeHtml(string body)
    {
        var withoutTags = HtmlTagRegex().Replace(body, " ");
        return WebUtility.HtmlDecode(withoutTags);
    }

    [GeneratedRegex(@"From:\s*(?<from>.{0,160}?@[^\s>]+>?)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FromLineRegex();

    [GeneratedRegex(@"</?[A-Za-z][^>]*>", RegexOptions.CultureInvariant)]
    private static partial Regex HtmlTagRegex();
}
