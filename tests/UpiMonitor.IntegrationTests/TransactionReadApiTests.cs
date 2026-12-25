using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Auth;
using UpiMonitor.Domain.Entities;
using UpiMonitor.Domain.Enums;
using UpiMonitor.Infrastructure.Persistence;

namespace UpiMonitor.IntegrationTests;

[Collection("postgres")]
public sealed class TransactionReadApiTests : IAsyncLifetime
{
    private readonly string _connectionString = PostgresTestEnvironment.RequireConnectionString();

    public async Task InitializeAsync()
    {
        await PostgresTestEnvironment.MigrateAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task List_requires_authentication()
    {
        using var factory = new AuthenticatedApiFactory(_connectionString);
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/transactions");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task List_returns_only_the_authenticated_users_transactions_newest_first()
    {
        var aliceUid = $"uid-{Guid.NewGuid():N}";
        var bobUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new AuthenticatedApiFactory(_connectionString);
        using var alice = CreateAuthenticatedClient(factory, "alice-txn", aliceUid, "alice@example.com");
        using var bob = CreateAuthenticatedClient(factory, "bob-txn", bobUid, "bob@example.com");
        await alice.GetAsync("/api/v1/me");
        await bob.GetAsync("/api/v1/me");

        var older = new DateTimeOffset(2026, 3, 19, 10, 0, 0, TimeSpan.Zero);
        var newer = new DateTimeOffset(2026, 3, 20, 10, 0, 0, TimeSpan.Zero);
        await SeedTransactionAsync(factory, aliceUid, "HDFC Bank", TransactionDirection.Credit, 86.00m, older, "111", "sender@upi");
        var newestId = await SeedTransactionAsync(factory, aliceUid, "HDFC Bank", TransactionDirection.Debit, 40.00m, newer, "222", "merchant@upi");
        await SeedTransactionAsync(factory, bobUid, "ICICI Bank", TransactionDirection.Credit, 10.00m, newer, "333", "other@upi");

        var response = await alice.GetAsync("/api/v1/transactions");
        var payload = await response.Content.ReadFromJsonAsync<TransactionListPayload>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(payload);
        Assert.Equal(2, payload.Items.Count);
        Assert.Equal(newestId, payload.Items[0].Id);
        Assert.Equal("debit", payload.Items[0].Direction);
        Assert.Equal("Detected from bank email", payload.Items[0].Provenance);
        Assert.Equal("merchant@upi", payload.Items[0].CounterpartyUpiId);
        Assert.DoesNotContain(payload.Items, item => item.UtrReference == "333");
        Assert.DoesNotContain("verified by bank", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task List_paginates_with_cursor_and_filters()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new AuthenticatedApiFactory(_connectionString);
        using var client = CreateAuthenticatedClient(factory, "page-txn", firebaseUid, "page@example.com");
        await client.GetAsync("/api/v1/me");

        await SeedTransactionAsync(factory, firebaseUid, "HDFC Bank", TransactionDirection.Credit, 10.00m, new DateTimeOffset(2026, 3, 18, 0, 0, 0, TimeSpan.Zero), "ref-1", "a@upi");
        await SeedTransactionAsync(factory, firebaseUid, "HDFC Bank", TransactionDirection.Debit, 20.00m, new DateTimeOffset(2026, 3, 19, 0, 0, 0, TimeSpan.Zero), "ref-2", "b@upi");
        await SeedTransactionAsync(factory, firebaseUid, "ICICI Bank", TransactionDirection.Debit, 30.00m, new DateTimeOffset(2026, 3, 20, 0, 0, 0, TimeSpan.Zero), "ref-3", "c@upi");

        var firstPage = await (await client.GetAsync("/api/v1/transactions?limit=2")).Content.ReadFromJsonAsync<TransactionListPayload>();
        Assert.NotNull(firstPage);
        Assert.Equal(2, firstPage.Items.Count);
        Assert.False(string.IsNullOrWhiteSpace(firstPage.NextCursor));

        var secondPage = await (await client.GetAsync($"/api/v1/transactions?limit=2&cursor={Uri.EscapeDataString(firstPage.NextCursor)}"))
            .Content.ReadFromJsonAsync<TransactionListPayload>();
        Assert.NotNull(secondPage);
        Assert.Single(secondPage.Items);
        Assert.Null(secondPage.NextCursor);
        Assert.DoesNotContain(secondPage.Items[0].Id, firstPage.Items.Select(item => item.Id));

        var filtered = await (await client.GetAsync("/api/v1/transactions?direction=debit&bank=HDFC%20Bank&q=ref-2"))
            .Content.ReadFromJsonAsync<TransactionListPayload>();
        Assert.NotNull(filtered);
        Assert.Single(filtered.Items);
        Assert.Equal("ref-2", filtered.Items[0].UtrReference);
    }

    [Fact]
    public async Task Detail_returns_events_and_hides_other_users_transactions()
    {
        var aliceUid = $"uid-{Guid.NewGuid():N}";
        var bobUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new AuthenticatedApiFactory(_connectionString);
        using var alice = CreateAuthenticatedClient(factory, "alice-detail", aliceUid, "alice-detail@example.com");
        using var bob = CreateAuthenticatedClient(factory, "bob-detail", bobUid, "bob-detail@example.com");
        await alice.GetAsync("/api/v1/me");
        await bob.GetAsync("/api/v1/me");

        var transactionId = await SeedTransactionAsync(
            factory,
            aliceUid,
            "HDFC Bank",
            TransactionDirection.Credit,
            86.00m,
            new DateTimeOffset(2026, 3, 20, 0, 0, 0, TimeSpan.Zero),
            "607849761732",
            "sender@upi",
            includeEvent: true);

        var own = await alice.GetAsync($"/api/v1/transactions/{transactionId}");
        var payload = await own.Content.ReadFromJsonAsync<TransactionDetailPayload>();
        var hidden = await bob.GetAsync($"/api/v1/transactions/{transactionId}");

        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.NotNull(payload);
        Assert.Equal("credit", payload.Direction);
        Assert.Equal("sender@upi", payload.CounterpartyUpiId);
        Assert.Equal("Detected from bank email", payload.Provenance);
        Assert.Single(payload.Events);
        Assert.Equal("credit", payload.Events[0].EventType);
        Assert.Equal("gmail-msg-1", payload.Events[0].SourceGmailMessageId);
        Assert.False(string.IsNullOrWhiteSpace(own.Headers.ETag?.Tag));
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
    }

    [Fact]
    public async Task Dashboard_summary_reports_detected_totals_for_the_user()
    {
        var aliceUid = $"uid-{Guid.NewGuid():N}";
        var bobUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new AuthenticatedApiFactory(_connectionString);
        using var alice = CreateAuthenticatedClient(factory, "alice-dash", aliceUid, "alice-dash@example.com");
        using var bob = CreateAuthenticatedClient(factory, "bob-dash", bobUid, "bob-dash@example.com");
        await alice.GetAsync("/api/v1/me");
        await bob.GetAsync("/api/v1/me");

        var at = new DateTimeOffset(2026, 3, 20, 0, 0, 0, TimeSpan.Zero);
        await SeedTransactionAsync(factory, aliceUid, "HDFC Bank", TransactionDirection.Credit, 86.00m, at, "c-1", "a@upi");
        await SeedTransactionAsync(factory, aliceUid, "HDFC Bank", TransactionDirection.Debit, 40.00m, at, "d-1", "b@upi");
        await SeedTransactionAsync(factory, bobUid, "HDFC Bank", TransactionDirection.Credit, 999.00m, at, "c-2", "c@upi");

        var response = await alice.GetAsync("/api/v1/dashboard/summary?from=2026-03-01T00:00:00Z&to=2026-03-31T00:00:00Z");
        var payload = await response.Content.ReadFromJsonAsync<DashboardSummaryPayload>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(payload);
        Assert.Equal(86.00m, payload.DetectedCreditTotal);
        Assert.Equal(40.00m, payload.DetectedDebitTotal);
        Assert.Equal(1, payload.DetectedCreditCount);
        Assert.Equal(1, payload.DetectedDebitCount);
        Assert.Contains("not account balances", payload.Description, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Invalid_filters_return_problem_details()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new AuthenticatedApiFactory(_connectionString);
        using var client = CreateAuthenticatedClient(factory, "bad-filter", firebaseUid, "bad@example.com");
        await client.GetAsync("/api/v1/me");

        var direction = await client.GetAsync("/api/v1/transactions?direction=sideways");
        var cursor = await client.GetAsync("/api/v1/transactions?cursor=not-a-cursor");
        var range = await client.GetAsync("/api/v1/dashboard/summary?from=2026-03-31T00:00:00Z&to=2026-03-01T00:00:00Z");

        Assert.Equal(HttpStatusCode.BadRequest, direction.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, cursor.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, range.StatusCode);
        Assert.Contains("Invalid", await direction.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    private static HttpClient CreateAuthenticatedClient(
        AuthenticatedApiFactory factory,
        string token,
        string firebaseUid,
        string email)
    {
        factory.Tokens.Verifier.Add(token, new FirebaseIdentity(firebaseUid, email));
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<Guid> SeedTransactionAsync(
        AuthenticatedApiFactory factory,
        string firebaseUid,
        string bankName,
        TransactionDirection direction,
        decimal amount,
        DateTimeOffset transactionAt,
        string utr,
        string upiId,
        bool includeEvent = false)
    {
        using var scope = factory.Services.CreateScope();
        var encryptor = scope.ServiceProvider.GetRequiredService<IEnvelopeEncryptor>();
        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var now = DateTimeOffset.UtcNow;
        var transaction = new Transaction
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Direction = direction,
            Amount = amount,
            Currency = "INR",
            CurrentStatus = TransactionStatus.Success,
            CounterpartyName = "TEST USER",
            CounterpartyUpiIdEncrypted = encryptor.Encrypt(upiId),
            MaskedAccountIdentifier = "**2732",
            BankName = bankName,
            UtrReference = utr,
            TransactionAt = transactionAt,
            FirstDetectedAt = transactionAt,
            LastUpdatedAt = transactionAt,
            Confidence = 0.900m,
            CreatedAt = now,
            UpdatedAt = now
        };
        dbContext.Transactions.Add(transaction);

        if (includeEvent)
        {
            var account = new GmailAccount
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                GoogleSubject = firebaseUid,
                GmailAddress = $"{firebaseUid}@example.com",
                GrantedScopes = ["https://www.googleapis.com/auth/gmail.readonly"],
                ConnectionStatus = GmailConnectionStatus.Disconnected,
                CreatedAt = now,
                UpdatedAt = now
            };
            var message = new IngestedMessage
            {
                Id = Guid.NewGuid(),
                GmailAccountId = account.Id,
                GmailMessageId = "gmail-msg-1",
                InternalDate = transactionAt,
                SenderDomain = "hdfcbank.net",
                Classification = MessageClassification.Transaction,
                ProcessingStatus = MessageProcessingStatus.Parsed,
                ParserName = "hdfc-upi-email",
                ParserVersion = "1.0.0",
                CreatedAt = now
            };
            dbContext.GmailAccounts.Add(account);
            dbContext.IngestedMessages.Add(message);
            dbContext.TransactionEvents.Add(new TransactionEvent
            {
                Id = Guid.NewGuid(),
                TransactionId = transaction.Id,
                SourceMessageId = message.Id,
                EventType = TransactionEventType.Credit,
                EventStatus = TransactionStatus.Success,
                Amount = amount,
                EventAt = transactionAt,
                ParserName = "hdfc-upi-email",
                ParserVersion = "1.0.0",
                Confidence = 0.900m,
                EventFingerprint = Guid.NewGuid().ToString("N"),
                CreatedAt = now
            });
        }

        await dbContext.SaveChangesAsync();
        return transaction.Id;
    }

    private AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_connectionString)
            .Options;
        return new AppDbContext(options);
    }
}

internal sealed record TransactionListPayload(
    IReadOnlyList<TransactionListItemPayload> Items,
    string? NextCursor);

internal sealed record TransactionListItemPayload(
    Guid Id,
    string Direction,
    decimal? Amount,
    string Currency,
    string Status,
    string? CounterpartyName,
    string? CounterpartyUpiId,
    string? MaskedAccountIdentifier,
    string? BankName,
    string? UtrReference,
    DateTimeOffset? TransactionAt,
    DateTimeOffset FirstDetectedAt,
    DateTimeOffset LastUpdatedAt,
    decimal? Confidence,
    string Provenance);

internal sealed record TransactionDetailPayload(
    Guid Id,
    string Direction,
    decimal? Amount,
    string Currency,
    string Status,
    string? CounterpartyName,
    string? CounterpartyUpiId,
    string? MaskedAccountIdentifier,
    string? BankName,
    string? UtrReference,
    DateTimeOffset? TransactionAt,
    DateTimeOffset FirstDetectedAt,
    DateTimeOffset LastUpdatedAt,
    decimal? Confidence,
    string Provenance,
    IReadOnlyList<TransactionEventPayload> Events);

internal sealed record TransactionEventPayload(
    Guid Id,
    string EventType,
    string EventStatus,
    decimal? Amount,
    DateTimeOffset? EventAt,
    string ParserName,
    string ParserVersion,
    decimal? Confidence,
    string? SourceGmailMessageId,
    DateTimeOffset? SourceReceivedAt,
    DateTimeOffset CreatedAt);

internal sealed record DashboardSummaryPayload(
    DateTimeOffset From,
    DateTimeOffset To,
    string Currency,
    decimal DetectedCreditTotal,
    decimal DetectedDebitTotal,
    int DetectedCreditCount,
    int DetectedDebitCount,
    string Description);
