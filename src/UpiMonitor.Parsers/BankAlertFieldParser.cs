using System.Text.RegularExpressions;
using UpiMonitor.Domain.Enums;

namespace UpiMonitor.Parsers;

internal static partial class BankAlertFieldParser
{
    public static ParseResult Parse(string text, string parserName, string version, string bankName)
    {
        if (IsNonPaymentNotice(text) && !HasCompletedMovement(text))
        {
            return ParseSupport.Review(parserName, version, "Bank mail is not a completed payment.");
        }

        var eventType = DetectEventType(text);
        if (eventType is null)
        {
            return LooksLikeTransaction(text)
                ? ParseSupport.Review(parserName, version, "Transaction type was not recognized.")
                : ParseSupport.Ignored(parserName, version);
        }

        var amount = FindTransactionAmount(text, eventType.Value);
        if (amount is null)
        {
            return ParseSupport.Review(parserName, version, "Transaction amount was missing or ambiguous.");
        }

        var account = FindAccount(text);
        var date = FindTransactionDate(text);
        if (eventType is TransactionEventType.Debit or TransactionEventType.Credit
            && (account is null || date is null))
        {
            return ParseSupport.Review(parserName, version, "Account or transaction date was missing.");
        }

        var utr = FindReference(text);
        var upi = FindUpiId(text);
        var name = FindCounterpartyName(text, upi);
        var warnings = new List<string>();
        if (string.IsNullOrWhiteSpace(utr))
        {
            warnings.Add("UTR was not present.");
        }

        return ParseSupport.Success(
            parserName,
            version,
            ParseSupport.CreateEvent(eventType.Value, amount, name, upi, account, bankName, utr, date),
            ParseSupport.ConfidenceFor(amount, date, utr),
            warnings);
    }

    public static bool MatchesAnyMarker(string text, IReadOnlyList<string> markers)
    {
        return markers.Any(marker => text.Contains(marker, StringComparison.OrdinalIgnoreCase));
    }

    private static TransactionEventType? DetectEventType(string text)
    {
        if (FailedRegex().IsMatch(text))
        {
            return TransactionEventType.Failed;
        }

        if (ReversalRegex().IsMatch(text))
        {
            return TransactionEventType.Reversal;
        }

        if (RefundRegex().IsMatch(text))
        {
            return TransactionEventType.Refund;
        }

        var accountDebit = AccountDebitRegex().Match(text);
        var accountCredit = AccountCreditRegex().Match(text);
        if (accountDebit.Success && !accountCredit.Success)
        {
            return TransactionEventType.Debit;
        }

        if (accountCredit.Success && !accountDebit.Success)
        {
            return TransactionEventType.Credit;
        }

        if (accountDebit.Success && accountCredit.Success)
        {
            return accountDebit.Index <= accountCredit.Index
                ? TransactionEventType.Debit
                : TransactionEventType.Credit;
        }

        var debit = DebitVerbRegex().IsMatch(text);
        var credit = CreditVerbRegex().IsMatch(text);
        if (debit && !credit)
        {
            return TransactionEventType.Debit;
        }

        if (credit && !debit)
        {
            return TransactionEventType.Credit;
        }

        return null;
    }

    private static decimal? FindTransactionAmount(string text, TransactionEventType eventType)
    {
        var candidates = new List<(int Index, decimal Amount)>();
        foreach (Match match in CurrencyAmountRegex().Matches(text))
        {
            if (IsBalanceContext(text, match.Index) || !ParseSupport.TryParseAmount(match.Groups["amount"].Value, out var amount))
            {
                continue;
            }

            candidates.Add((match.Index, amount));
        }

        foreach (Match match in BareMovementAmountRegex().Matches(text))
        {
            if (!ParseSupport.TryParseAmount(match.Groups["amount"].Value, out var amount))
            {
                continue;
            }

            candidates.Add((match.Index, amount));
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        var anchor = FindAmountAnchor(text, eventType);
        var chosen = candidates
            .OrderBy(candidate => Math.Abs(candidate.Index - anchor))
            .ThenBy(candidate => candidate.Index)
            .First();
        var distinctNearby = candidates
            .Where(candidate => Math.Abs(candidate.Index - anchor) <= Math.Abs(chosen.Index - anchor) + 8)
            .Select(candidate => candidate.Amount)
            .Distinct()
            .ToList();
        return distinctNearby.Count == 1 ? chosen.Amount : null;
    }

    private static int FindAmountAnchor(string text, TransactionEventType eventType)
    {
        var pattern = eventType switch
        {
            TransactionEventType.Credit or TransactionEventType.Refund => CreditVerbRegex(),
            TransactionEventType.Reversal => ReversalRegex(),
            TransactionEventType.Failed => FailedRegex(),
            _ => DebitVerbRegex()
        };
        var match = pattern.Match(text);
        return match.Success ? match.Index : 0;
    }

    private static bool IsBalanceContext(string text, int index)
    {
        var start = Math.Max(0, index - 28);
        var window = text[start..index];
        return BalanceHintRegex().IsMatch(window);
    }

    private static string? FindAccount(string text)
    {
        var match = AccountRegex().Match(text);
        return match.Success ? match.Groups["account"].Value : null;
    }

    private static DateTimeOffset? FindTransactionDate(string text)
    {
        DateTimeOffset? preferred = null;
        DateTimeOffset? fallback = null;
        foreach (Match match in DateRegex().Matches(text))
        {
            var parsed = ParseSupport.ParseIndiaDate(match.Groups["date"].Value)
                ?? ParseSupport.ParseIndiaDate(match.Groups["datetime"].Success ? match.Groups["datetime"].Value : null);
            if (parsed is null)
            {
                continue;
            }

            fallback ??= parsed;
            var prefixStart = Math.Max(0, match.Index - 12);
            var prefix = text[prefixStart..match.Index];
            if (prefix.Contains("on", StringComparison.OrdinalIgnoreCase))
            {
                preferred = parsed;
                break;
            }
        }

        return preferred ?? fallback;
    }

    private static string? FindReference(string text)
    {
        var match = ReferenceRegex().Match(text);
        return match.Success ? match.Groups["utr"].Value : null;
    }

    private static string? FindUpiId(string text)
    {
        var labeled = LabeledUpiRegex().Match(text);
        if (labeled.Success)
        {
            return labeled.Groups["vpa"].Value;
        }

        foreach (Match match in UpiRegex().Matches(text))
        {
            var value = match.Groups["vpa"].Value;
            if (value.Contains('@', StringComparison.Ordinal)
                && !value.EndsWith(".com", StringComparison.OrdinalIgnoreCase)
                && !value.EndsWith(".in", StringComparison.OrdinalIgnoreCase)
                && !value.EndsWith(".net", StringComparison.OrdinalIgnoreCase))
            {
                return value;
            }
        }

        return null;
    }

    private static string? FindCounterpartyName(string text, string? upi)
    {
        if (!string.IsNullOrWhiteSpace(upi))
        {
            var afterUpi = Regex.Match(
                text,
                Regex.Escape(upi) + @"\s+(?<name>[A-Za-z][A-Za-z0-9 .&'-]{1,60}?)(?=\s+on\s+|$)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (afterUpi.Success)
            {
                return CleanName(afterUpi.Groups["name"].Value);
            }

            var parenthetical = Regex.Match(
                text,
                Regex.Escape(upi) + @"\s*\((?<name>[A-Za-z][A-Za-z0-9 .&'-]{1,60}?)\)",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (parenthetical.Success)
            {
                return CleanName(parenthetical.Groups["name"].Value);
            }
        }

        foreach (var regex in new[] { PayeeRegex(), PayerRegex(), IciciPayeeRegex() })
        {
            var match = regex.Match(text);
            if (match.Success)
            {
                return CleanName(match.Groups["name"].Value);
            }
        }

        return null;
    }

    private static string? CleanName(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var name = raw.Trim().TrimEnd('.', ',', ';', '-');
        return string.IsNullOrWhiteSpace(name) ? null : name;
    }

    private static bool HasCompletedMovement(string text)
    {
        return DebitVerbRegex().IsMatch(text)
            || CreditVerbRegex().IsMatch(text)
            || FailedRegex().IsMatch(text)
            || RefundRegex().IsMatch(text)
            || ReversalRegex().IsMatch(text);
    }

    private static bool IsNonPaymentNotice(string text)
    {
        return NonPaymentRegex().IsMatch(text);
    }

    private static bool LooksLikeTransaction(string text)
    {
        return text.Contains("upi", StringComparison.OrdinalIgnoreCase)
            || text.Contains("vpa", StringComparison.OrdinalIgnoreCase)
            || text.Contains("debit", StringComparison.OrdinalIgnoreCase)
            || text.Contains("credit", StringComparison.OrdinalIgnoreCase)
            || text.Contains("amount", StringComparison.OrdinalIgnoreCase)
            || text.Contains("account", StringComparison.OrdinalIgnoreCase)
            || text.Contains("a/c", StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(@"\b(?:failed|declined|unsuccessful|could not be processed)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FailedRegex();

    [GeneratedRegex(@"\b(?:reversed|reversal)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReversalRegex();

    [GeneratedRegex(@"\brefund(?:ed)?\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RefundRegex();

    [GeneratedRegex(@"\b(?:debited|debit|spent|withdrawn)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DebitVerbRegex();

    [GeneratedRegex(@"\b(?:credited|credit|deposited|received)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CreditVerbRegex();

    [GeneratedRegex(
        @"(?:account|a/c|acct)\s+[xX*\d]+\s+(?:is\s+|has\s+a\s+|has\s+been\s+)?(?:debited|debit)\b|(?:has been\s+)?debited\s+from\s+(?:your\s+)?(?:account|a/c|acct)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AccountDebitRegex();

    [GeneratedRegex(
        @"(?:account|a/c|acct)\s+[xX*\d]+\s+(?:is\s+|has\s+a\s+|has\s+been\s+)?(?:credited|credit)\b|(?:has been\s+|is successfully\s+)?credited\s+to\s+(?:your\s+)?(?:account|a/c|acct)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AccountCreditRegex();

    [GeneratedRegex(
        @"(?:INR|Rs\.?|₹)\s*(?<amount>[\d,]+(?:\.\d{1,2})?)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CurrencyAmountRegex();

    [GeneratedRegex(
        @"(?:debited|credited)\s+by\s+(?<amount>[\d,]+\.\d{1,2})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BareMovementAmountRegex();

    [GeneratedRegex(@"\b(?:avl|available|balance|bal|limit|due)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BalanceHintRegex();

    [GeneratedRegex(
        @"(?:account|a/c|acct)(?:\s+no\.?)?\s*(?:ending(?:\s+with)?\s+)?(?<account>(?:[xX*]+|\*{2})?\d{2,})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AccountRegex();

    [GeneratedRegex(
        @"(?<datetime>\d{2}[-/]\d{2}[-/]\d{2,4}\s+\d{2}:\d{2}(?::\d{2})?|\d{4}-\d{2}-\d{2}(?:\s+\d{2}:\d{2}:\d{2})?)|(?<date>\d{2}[-/]\d{2}[-/]\d{2,4}|\d{2}[- ][A-Za-z]{3}[- ]?\d{2,4}|\d{2}[A-Za-z]{3}\d{2,4}|\d{4}-\d{2}-\d{2})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DateRegex();

    [GeneratedRegex(
        @"(?:UPI transaction reference number is|UPI Ref(?:erence)?(?:\s*No\.?)?|UPI:|Refno|Ref(?:erence)?(?:\s*(?:No\.?|Number|#))?|UTR|RRN)\s*[:\-]?\s*(?<utr>\d{6,})",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ReferenceRegex();

    [GeneratedRegex(@"VPA\s+(?<vpa>[\w.\-*]+@[\w.\-]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LabeledUpiRegex();

    [GeneratedRegex(@"(?<vpa>[\w.\-*]+@[\w.\-]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UpiRegex();

    [GeneratedRegex(
        @"(?:trf to|transferred to|transfer to|paid to)\s+(?<name>[A-Za-z][A-Za-z0-9 .&'-]{1,60}?)(?=\s+Ref|\s+Avl|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PayeeRegex();

    [GeneratedRegex(
        @"(?:deposit by transfer from|transfer from|transferred from|received from|trf from|from)\s+(?<name>[A-Za-z][A-Za-z0-9 .&'-]{1,60}?)(?=\s+Ref|\s+Avl|\s+UPI|$)",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PayerRegex();

    [GeneratedRegex(
        @";\s*(?<name>[A-Za-z][A-Za-z0-9 .&'-]{1,60}?)\s+credited\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex IciciPayeeRegex();

    [GeneratedRegex(
        @"\b(?:due tomorrow|will be debited|is due|collect request|payment request|mandate|otp|one time password)\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex NonPaymentRegex();
}
