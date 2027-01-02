using UpiMonitor.Domain.Enums;
using UpiMonitor.Parsers;
using UpiMonitor.Parsers.Banks;

namespace UpiMonitor.ParserTests;

public sealed class BankParserTests
{
    [Fact]
    public void Hdfc_parses_debit_credit_failed_refund_and_reversal()
    {
        var parser = new HdfcUpiEmailParser();

        AssertEvent(parser, "hdfc-debit.txt", TransactionEventType.Debit, 900.00m, "merchant@upi");
        AssertEvent(parser, "hdfc-credit.txt", TransactionEventType.Credit, 86.00m, "sender@upi");
        AssertEvent(parser, "hdfc-failed.txt", TransactionEventType.Failed, 900.00m, null);
        AssertEvent(parser, "hdfc-refund.txt", TransactionEventType.Refund, 150.00m, null);
        AssertEvent(parser, "hdfc-reversal.txt", TransactionEventType.Reversal, 150.00m, null);
    }

    [Fact]
    public void Hdfc_missing_utr_is_medium_confidence_and_unknown_upi_needs_review()
    {
        var parser = new HdfcUpiEmailParser();
        var missingUtr = parser.Parse(Message("HDFC Bank <alerts@hdfcbank.net>", "UPI credit", Read("hdfc-missing-utr.txt")));
        var unknown = parser.Parse(Message("HDFC Bank <alerts@hdfcbank.net>", "UPI mandate", Read("hdfc-unknown.txt")));

        Assert.Equal(ParseConfidence.Medium, missingUtr.Confidence);
        Assert.Contains("UTR was not present.", missingUtr.Warnings);
        Assert.True(unknown.RequiresReview);
        Assert.Empty(unknown.Events);
    }

    [Fact]
    public void Icici_parses_debit_and_credit()
    {
        var parser = new IciciUpiEmailParser();

        AssertEvent(parser, "icici-debit.txt", TransactionEventType.Debit, 250.00m, null, "ICICI Bank <alerts@icicibank.com>");
        AssertEvent(parser, "icici-credit.txt", TransactionEventType.Credit, 2000.00m, null, "ICICI Bank <alerts@icicibank.com>");
    }

    [Fact]
    public void Sbi_parses_debit_and_credit()
    {
        var parser = new SbiUpiEmailParser();

        AssertEvent(parser, "sbi-debit.txt", TransactionEventType.Debit, 450.00m, null, "SBI <cbsalerts.sbi@alerts.sbi.co.in>");
        AssertEvent(parser, "sbi-credit.txt", TransactionEventType.Credit, 500.00m, null, "SBI <cbsalerts.sbi@alerts.sbi.co.in>");
    }

    [Fact]
    public void Sbi_parses_account_debit_by_transfer_email_and_ignores_available_balance()
    {
        var parser = new SbiUpiEmailParser();
        var result = parser.Parse(Message(
            "SBI <cbsalerts.sbi@alerts.sbi.co.in>",
            "Transaction Alert",
            Read("sbi-transfer-debit.txt")));

        Assert.Equal(MessageClassification.Transaction, result.Classification);
        Assert.Single(result.Events);
        Assert.Equal(TransactionEventType.Debit, result.Events[0].EventType);
        Assert.Equal(236.00m, result.Events[0].Amount);
        Assert.Equal("XXXXX1234", result.Events[0].MaskedAccountIdentifier);
        Assert.Equal(ParseConfidence.Medium, result.Confidence);
        Assert.Contains("UTR was not present.", result.Warnings);
        Assert.False(result.RequiresReview);
        Assert.Equal("2.1.0", result.ParserVersion);
    }

    [Fact]
    public void Sbi_parses_deposit_credit_and_ignores_available_balance()
    {
        var parser = new SbiUpiEmailParser();
        var result = parser.Parse(Message(
            "SBI <cbsalerts.sbi@alerts.sbi.co.in>",
            "Transaction Alert",
            Read("sbi-deposit-credit.txt")));

        Assert.Equal(MessageClassification.Transaction, result.Classification);
        Assert.Single(result.Events);
        Assert.Equal(TransactionEventType.Credit, result.Events[0].EventType);
        Assert.Equal(3015.00m, result.Events[0].Amount);
        Assert.Equal("XXXXX1234", result.Events[0].MaskedAccountIdentifier);
        Assert.Equal("TEST FINANCE LTD", result.Events[0].CounterpartyName);
        Assert.Equal(ParseConfidence.Medium, result.Confidence);
        Assert.False(result.RequiresReview);
        Assert.Equal("2.1.0", result.ParserVersion);
    }

    [Fact]
    public void Sbi_parses_nach_debit_and_inr_debited_alerts()
    {
        var parser = new SbiUpiEmailParser();
        var nach = parser.Parse(Message(
            "SBI <cbsalerts.sbi@alerts.sbi.co.in>",
            "Transaction Alert",
            "Dear Customer, Your A/C XXXXX1234 has a debit by NACH of Rs 2,689.23 on 07/11/26. Avl Bal Rs 1,13,884.59. Download YONO - SBI"));
        var inr = parser.Parse(Message(
            "SBI <cbsalerts.sbi@alerts.sbi.co.in>",
            "Transaction Alert",
            "Your A/C XXXXX1234 Debited INR 27,300.00 on 19/12/26 -Transferred to Mrs. TEST USER. Avl Balance INR 23,389.83-SBI"));

        Assert.Equal(TransactionEventType.Debit, nach.Events[0].EventType);
        Assert.Equal(2689.23m, nach.Events[0].Amount);
        Assert.False(nach.RequiresReview);
        Assert.Equal(TransactionEventType.Debit, inr.Events[0].EventType);
        Assert.Equal(27300.00m, inr.Events[0].Amount);
        Assert.Equal("Mrs. TEST USER", inr.Events[0].CounterpartyName);
        Assert.False(inr.RequiresReview);
    }

    [Fact]
    public void Sbi_parses_account_credit_by_transfer_email()
    {
        var parser = new SbiUpiEmailParser();
        var result = parser.Parse(Message(
            "SBI <cbsalerts.sbi@alerts.sbi.co.in>",
            "Transaction Alert",
            "Dear Customer, Your A/C XXXXX1234 has a credit by transfer of Rs 500.00 on 19/11/26. Avl Bal Rs 4,432.86.-SBI"));

        Assert.Equal(TransactionEventType.Credit, result.Events[0].EventType);
        Assert.Equal(500.00m, result.Events[0].Amount);
        Assert.False(result.RequiresReview);
    }

    [Fact]
    public void Forwarded_sbi_transfer_debit_is_rewritten_and_parsed()
    {
        var registry = ParserComposition.CreateDefaultRegistry();
        var body = """
            ---------- Forwarded message ---------
            From: SBI <cbsalerts.sbi@alerts.sbi.co.in>
            Date: Thu, 19 Nov 2026
            Subject: Transaction Alert
            To: user@gmail.com

            """ + Read("sbi-transfer-debit.txt");
        var forwarded = Message("User <user@gmail.com>", "Fwd: Transaction Alert", body);

        var rewritten = ForwardedBankMail.TryRewrite(forwarded, registry);

        Assert.NotNull(rewritten);
        Assert.Equal("sbi-upi-email", registry.Select(rewritten)?.ParserName);
        Assert.Equal(236.00m, registry.Select(rewritten)!.Parse(rewritten).Events[0].Amount);
    }

    [Fact]
    public void Registry_selects_bank_parser_and_classifier_ignores_other_senders()
    {
        var registry = ParserComposition.CreateDefaultRegistry();
        var classifier = new MessageClassifier(registry);
        var hdfc = Message("HDFC Bank <alerts@hdfcbank.net>", "UPI debit", Read("hdfc-debit.txt"));
        var other = Message("Shop <noreply@store.example>", "Sale", "Thanks for shopping.");
        var forwarded = Message("User <user@gmail.com>", "Fwd: UPI debit", Read("hdfc-debit.txt"));

        Assert.Equal("hdfc-upi-email", registry.Select(hdfc)?.ParserName);
        Assert.Equal(MessageClassification.Transaction, classifier.Classify(hdfc));
        Assert.Equal(MessageClassification.NonTransaction, classifier.Classify(other));
        Assert.Equal(MessageClassification.NonTransaction, classifier.Classify(forwarded));
        Assert.Null(registry.Select(other));
        Assert.Null(registry.Select(forwarded));
    }

    [Fact]
    public void Registry_covers_indian_banks_with_unique_sender_domains()
    {
        var registry = ParserComposition.CreateDefaultRegistry();
        var domains = registry.Parsers.SelectMany(parser => parser.SenderDomains).ToList();

        Assert.True(registry.Parsers.Count >= 100);
        Assert.Equal(domains.Count, domains.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal(registry.Parsers.Count, registry.Parsers.Select(parser => parser.ParserName).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(registry.Parsers.Count, registry.Parsers.Select(parser => parser.BankName).Distinct(StringComparer.Ordinal).Count());
    }

    [Theory]
    [InlineData("Axis Bank <alerts@axis.bank.in>", "axis-upi-email", "Axis Bank")]
    [InlineData("Axis Bank <alerts@axisbank.com>", "axis-upi-email", "Axis Bank")]
    [InlineData("PNB <alerts@pnb.co.in>", "pnb-upi-email", "Punjab National Bank")]
    [InlineData("Kotak <alerts@kotak.bank.in>", "kotak-upi-email", "Kotak Mahindra Bank")]
    [InlineData("Yes Bank <alerts@yes.bank.in>", "yes-upi-email", "Yes Bank")]
    [InlineData("Kerala Gramin <alerts@kgb.bank.in>", "kgb-upi-email", "Kerala Grameena Bank")]
    [InlineData("Airtel Payments Bank <alerts@airtelbank.com>", "airtel-upi-email", "Airtel Payments Bank")]
    public void Additional_bank_sender_is_parsed_from_account_fields(string from, string parserName, string bankName)
    {
        var registry = ParserComposition.CreateDefaultRegistry();
        var classifier = new MessageClassifier(registry);
        var message = Message(
            from,
            "Transaction Alert",
            "Your A/C XXXXX1234 Credited INR 1,250.00 on 15/12/26 - Deposit by transfer from TEST PAYER. Avl Bal INR 2,000.00");

        var parser = registry.Select(message);
        var result = parser!.Parse(message);

        Assert.Equal(parserName, parser.ParserName);
        Assert.Equal(bankName, parser.BankName);
        Assert.Equal(MessageClassification.Transaction, classifier.Classify(message));
        Assert.Single(result.Events);
        Assert.Equal(TransactionEventType.Credit, result.Events[0].EventType);
        Assert.Equal(1250.00m, result.Events[0].Amount);
        Assert.Equal("XXXXX1234", result.Events[0].MaskedAccountIdentifier);
        Assert.Equal(bankName, result.Events[0].BankName);
        Assert.False(result.RequiresReview);
    }

    [Fact]
    public void Forwarded_bank_mail_is_rewritten_from_original_sender()
    {
        var registry = ParserComposition.CreateDefaultRegistry();
        var classifier = new MessageClassifier(registry);
        var body = """
            ---------- Forwarded message ---------
            From: SBI <cbsalerts.sbi@alerts.sbi.co.in>
            Date: Mon, 1 Oct 2026
            Subject: UPI debit
            To: user@gmail.com

            """ + Read("sbi-debit.txt");
        var forwarded = Message("User <user@gmail.com>", "Fwd: UPI debit", body);

        var rewritten = ForwardedBankMail.TryRewrite(forwarded, registry);

        Assert.NotNull(rewritten);
        Assert.Equal("SBI <cbsalerts.sbi@alerts.sbi.co.in>", rewritten.From);
        Assert.Equal("sbi-upi-email", registry.Select(rewritten)?.ParserName);
        Assert.Equal(MessageClassification.Transaction, classifier.Classify(rewritten));
        Assert.Equal(450.00m, registry.Select(rewritten)!.Parse(rewritten).Events[0].Amount);
    }

    [Fact]
    public void Forwarded_bank_mail_can_use_template_when_original_sender_is_missing()
    {
        var registry = ParserComposition.CreateDefaultRegistry();
        var forwarded = Message("User <user@gmail.com>", "Fwd: UPI debit", Read("sbi-debit.txt"));

        var rewritten = ForwardedBankMail.TryRewrite(forwarded, registry);

        Assert.NotNull(rewritten);
        Assert.Equal("sbi-upi-email", registry.Select(rewritten)?.ParserName);
        Assert.Equal(450.00m, registry.Select(rewritten)!.Parse(rewritten).Events[0].Amount);
    }

    [Fact]
    public void Unrelated_mail_is_not_rewritten_as_bank_mail()
    {
        var registry = ParserComposition.CreateDefaultRegistry();
        var other = Message("Shop <noreply@store.example>", "Sale", "Thanks for shopping.");

        Assert.Null(ForwardedBankMail.TryRewrite(other, registry));
    }

    [Fact]
    public void Hdfc_parses_account_ending_debit_with_masked_vpa()
    {
        var parser = new HdfcUpiEmailParser();
        var result = parser.Parse(Message(
            "HDFC Bank InstaAlerts <alerts@hdfcbank.bank.in>",
            "Debit alert",
            Read("hdfc-ending-debit.txt")));

        Assert.Equal(MessageClassification.Transaction, result.Classification);
        Assert.Single(result.Events);
        Assert.Equal(TransactionEventType.Debit, result.Events[0].EventType);
        Assert.Equal(30.00m, result.Events[0].Amount);
        Assert.Equal("9210", result.Events[0].MaskedAccountIdentifier);
        Assert.Equal("*********iwvz@pty", result.Events[0].CounterpartyUpiId);
        Assert.Equal("BIKANER SWEETS", result.Events[0].CounterpartyName);
        Assert.Equal("700268893935", result.Events[0].UtrReference);
        Assert.False(result.RequiresReview);
    }

    [Fact]
    public void Forwarded_hdfc_account_ending_debit_is_rewritten_and_parsed()
    {
        var registry = ParserComposition.CreateDefaultRegistry();
        var body = """
            ---------- Forwarded message ---------
            From: HDFC Bank InstaAlerts <alerts@hdfcbank.bank.in>
            Date: Fri, 2 Jan 2027
            Subject: Debit alert
            To: user@gmail.com

            """ + Read("hdfc-ending-debit.txt");
        var forwarded = Message("User <user@gmail.com>", "Fwd: Debit alert", body);

        var rewritten = ForwardedBankMail.TryRewrite(forwarded, registry);

        Assert.NotNull(rewritten);
        Assert.Equal("HDFC Bank InstaAlerts <alerts@hdfcbank.bank.in>", rewritten.From);
        var parsed = registry.Select(rewritten)!.Parse(rewritten);
        Assert.Equal(30.00m, parsed.Events[0].Amount);
        Assert.Equal("9210", parsed.Events[0].MaskedAccountIdentifier);
        Assert.False(parsed.RequiresReview);
    }

    [Fact]
    public void Html_body_is_normalized_before_hdfc_parse()
    {
        var parser = new HdfcUpiEmailParser();
        var html = "<html><body><p>Rs.900.00 has been debited from account **2732 to VPA merchant@upi MERCHANT NAME on 19-03-26.</p><p>Your UPI transaction reference number is 607849761732.</p></body></html>";
        var result = parser.Parse(Message("HDFC Bank <alerts@hdfcbank.net>", "UPI debit", html));

        Assert.Single(result.Events);
        Assert.Equal(900.00m, result.Events[0].Amount);
        Assert.Equal("INR", result.Events[0].Currency);
    }

    private static void AssertEvent(
        ITransactionEmailParser parser,
        string fixture,
        TransactionEventType eventType,
        decimal amount,
        string? upiId,
        string from = "HDFC Bank <alerts@hdfcbank.net>")
    {
        var result = parser.Parse(Message(from, "UPI alert", Read(fixture)));

        Assert.Equal(MessageClassification.Transaction, result.Classification);
        Assert.Single(result.Events);
        Assert.Equal(eventType, result.Events[0].EventType);
        Assert.Equal(amount, result.Events[0].Amount);
        Assert.Equal("INR", result.Events[0].Currency);
        Assert.Equal(upiId, result.Events[0].CounterpartyUpiId);
        Assert.False(result.RequiresReview);
    }

    private static EmailMessage Message(string from, string subject, string body)
    {
        return new EmailMessage("msg-1", from, subject, body, DateTimeOffset.UtcNow);
    }

    private static string Read(string fixture)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "Fixtures", fixture);
        return File.ReadAllText(path);
    }
}
