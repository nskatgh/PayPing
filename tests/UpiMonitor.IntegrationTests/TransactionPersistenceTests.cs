using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UpiMonitor.Api;
using UpiMonitor.Application.Auth;
using UpiMonitor.Application.Gmail;
using UpiMonitor.Domain.Enums;
using UpiMonitor.Infrastructure.Persistence;

namespace UpiMonitor.IntegrationTests;

[Collection("postgres")]
public sealed class TransactionPersistenceTests : IAsyncLifetime
{
    private readonly string _connectionString = PostgresTestEnvironment.RequireConnectionString();

    public async Task InitializeAsync()
    {
        await PostgresTestEnvironment.MigrateAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Duplicate_sync_does_not_create_duplicate_transactions()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = CreateHdfcFactory(firebaseUid, "msg-dup", CreditBody("607849761801"));
        using var client = CreateAuthenticatedClient(factory, "txn-dup", firebaseUid);
        await ConnectGmailAsync(client);
        await ProcessDueJobsAsync(factory);
        await EnqueueJobAsync(firebaseUid);
        await ProcessDueJobsAsync(factory);

        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var transaction = await dbContext.Transactions.SingleAsync(entity => entity.UserId == user.Id);
        Assert.Equal(1, await dbContext.TransactionEvents.CountAsync(entity => entity.TransactionId == transaction.Id));
    }

    [Fact]
    public async Task Same_utr_from_later_email_appends_event_to_existing_transaction()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = CreateHdfcFactory(firebaseUid, "msg-credit", CreditBody("607849761802"));
        using var client = CreateAuthenticatedClient(factory, "txn-utr", firebaseUid);
        await ConnectGmailAsync(client);
        await ProcessDueJobsAsync(factory);

        factory.Gmail.HistoryMessageIds.Add("msg-refund");
        factory.Gmail.Messages["msg-refund"] = Metadata("msg-refund");
        factory.Gmail.Contents["msg-refund"] = Content(
            "msg-refund",
            "Dear Customer, Rs.86.00 UPI refund has been credited to account **2732 on 21-03-26. Your UPI transaction reference number is 607849761802.");
        await EnqueueJobAsync(firebaseUid);
        await ProcessDueJobsAsync(factory);

        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var transaction = await dbContext.Transactions.SingleAsync(entity => entity.UserId == user.Id);
        var events = await dbContext.TransactionEvents.Where(entity => entity.TransactionId == transaction.Id).ToListAsync();

        Assert.Equal(TransactionStatus.Refunded, transaction.CurrentStatus);
        Assert.Equal(2, events.Count);
        Assert.Contains(events, entity => entity.EventType == TransactionEventType.Credit);
        Assert.Contains(events, entity => entity.EventType == TransactionEventType.Refund);
    }

    [Fact]
    public async Task Same_no_utr_payment_from_later_email_appends_event_to_existing_transaction()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = CreateSbiFactory(firebaseUid, "msg-sbi-1", SbiDepositBody("15/12/26", "PIRAMAL FINANCE LTD"));
        using var client = CreateAuthenticatedClient(factory, "txn-fallback", firebaseUid);
        await ConnectGmailAsync(client);
        await ProcessDueJobsAsync(factory);

        AddHistoryMessage(factory, "msg-sbi-2", SbiDepositBody("15/12/26", "PIRAMAL FINANCE LTD"));
        await EnqueueJobAsync(firebaseUid);
        await ProcessDueJobsAsync(factory);

        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var transaction = await dbContext.Transactions.SingleAsync(entity => entity.UserId == user.Id);
        var events = await dbContext.TransactionEvents.Where(entity => entity.TransactionId == transaction.Id).ToListAsync();

        Assert.Equal(3015.00m, transaction.Amount);
        Assert.Null(transaction.UtrReference);
        Assert.Equal("XXXXX405627", transaction.MaskedAccountIdentifier);
        Assert.Equal("PIRAMAL FINANCE LTD", transaction.CounterpartyName);
        Assert.Equal(2, events.Count);
        Assert.Equal(1, await dbContext.NotificationOutbox.CountAsync(entity => entity.UserId == user.Id));
    }

    [Fact]
    public async Task Same_amount_no_utr_payments_on_different_dates_stay_separate()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = CreateSbiFactory(firebaseUid, "msg-sbi-day-1", SbiDepositBody("15/12/26", "PIRAMAL FINANCE LTD"));
        using var client = CreateAuthenticatedClient(factory, "txn-fallback-date", firebaseUid);
        await ConnectGmailAsync(client);
        await ProcessDueJobsAsync(factory);

        AddHistoryMessage(factory, "msg-sbi-day-2", SbiDepositBody("16/12/26", "PIRAMAL FINANCE LTD"));
        await EnqueueJobAsync(firebaseUid);
        await ProcessDueJobsAsync(factory);

        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        Assert.Equal(2, await dbContext.Transactions.CountAsync(entity => entity.UserId == user.Id));
    }

    [Fact]
    public async Task Same_amount_no_utr_payments_with_different_counterparties_stay_separate()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = CreateSbiFactory(firebaseUid, "msg-sbi-party-1", SbiDepositBody("15/12/26", "PIRAMAL FINANCE LTD"));
        using var client = CreateAuthenticatedClient(factory, "txn-fallback-party", firebaseUid);
        await ConnectGmailAsync(client);
        await ProcessDueJobsAsync(factory);

        AddHistoryMessage(factory, "msg-sbi-party-2", SbiDepositBody("15/12/26", "OTHER FINANCE LTD"));
        await EnqueueJobAsync(firebaseUid);
        await ProcessDueJobsAsync(factory);

        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        Assert.Equal(2, await dbContext.Transactions.CountAsync(entity => entity.UserId == user.Id));
    }

    [Fact]
    public async Task Review_required_parse_does_not_create_transaction()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = CreateHdfcFactory(
            firebaseUid,
            "msg-unknown",
            "Dear Customer, your UPI mandate of Rs.199.00 is due tomorrow.");
        using var client = CreateAuthenticatedClient(factory, "txn-review", firebaseUid);
        await ConnectGmailAsync(client);
        await ProcessDueJobsAsync(factory);

        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var account = await dbContext.GmailAccounts.SingleAsync(entity => entity.UserId == user.Id);
        var message = await dbContext.IngestedMessages.SingleAsync(entity => entity.GmailAccountId == account.Id);

        Assert.Equal(MessageProcessingStatus.ReviewRequired, message.ProcessingStatus);
        Assert.Equal(0, await dbContext.Transactions.CountAsync(entity => entity.UserId == user.Id));
    }

    private GmailApiFactory CreateHdfcFactory(string firebaseUid, string messageId, string body)
    {
        var factory = new GmailApiFactory(_connectionString);
        factory.Google.Email = $"{firebaseUid}@example.com";
        factory.Google.Subject = firebaseUid;
        factory.Gmail.LookbackMessageIds.Add(messageId);
        factory.Gmail.Messages[messageId] = Metadata(messageId);
        factory.Gmail.Contents[messageId] = Content(messageId, body);
        return factory;
    }

    private GmailApiFactory CreateSbiFactory(string firebaseUid, string messageId, string body)
    {
        var factory = new GmailApiFactory(_connectionString);
        factory.Google.Email = $"{firebaseUid}@example.com";
        factory.Google.Subject = firebaseUid;
        factory.Gmail.LookbackMessageIds.Add(messageId);
        factory.Gmail.Messages[messageId] = SbiMetadata(messageId);
        factory.Gmail.Contents[messageId] = SbiContent(messageId, body);
        return factory;
    }

    private static void AddHistoryMessage(GmailApiFactory factory, string messageId, string body)
    {
        factory.Gmail.HistoryMessageIds.Add(messageId);
        factory.Gmail.Messages[messageId] = SbiMetadata(messageId);
        factory.Gmail.Contents[messageId] = SbiContent(messageId, body);
    }

    private static GmailMessageMetadata Metadata(string messageId)
    {
        return new GmailMessageMetadata(
            messageId,
            "thread-1",
            DateTimeOffset.UtcNow,
            "HDFC Bank <alerts@hdfcbank.net>",
            "UPI txn alert");
    }

    private static GmailMessageMetadata SbiMetadata(string messageId)
    {
        return new GmailMessageMetadata(
            messageId,
            "thread-sbi",
            DateTimeOffset.UtcNow,
            "SBI <cbsalerts.sbi@alerts.sbi.co.in>",
            "Transaction Alert");
    }

    private static GmailMessageContent Content(string messageId, string body)
    {
        return new GmailMessageContent(
            messageId,
            "thread-1",
            DateTimeOffset.UtcNow,
            "HDFC Bank <alerts@hdfcbank.net>",
            "UPI txn alert",
            body);
    }

    private static GmailMessageContent SbiContent(string messageId, string body)
    {
        return new GmailMessageContent(
            messageId,
            "thread-sbi",
            DateTimeOffset.UtcNow,
            "SBI <cbsalerts.sbi@alerts.sbi.co.in>",
            "Transaction Alert",
            body);
    }

    private static string CreditBody(string utr)
    {
        return $"Dear Customer, Rs.86.00 is successfully credited to your account **2732 by VPA sender@upi TEST USER on 20-03-26. Your UPI transaction reference number is {utr}.";
    }

    private static string SbiDepositBody(string date, string counterparty)
    {
        return $"Your A/C XXXXX405627 Credited INR 3,015.00 on {date} -Deposit by transfer from {counterparty}. Avl Bal INR 5,540.67-SBI";
    }

    private static HttpClient CreateAuthenticatedClient(GmailApiFactory factory, string token, string firebaseUid)
    {
        factory.Tokens.Verifier.Add(token, new FirebaseIdentity(firebaseUid, $"{firebaseUid}@example.com"));
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task ConnectGmailAsync(HttpClient client)
    {
        var sessionResponse = await client.PostAsync("/api/v1/gmail/connect-sessions", content: null);
        sessionResponse.EnsureSuccessStatusCode();
        var session = await sessionResponse.Content.ReadFromJsonAsync<ConnectSessionPayload>();
        Assert.NotNull(session);
        var state = GetQueryValue(session.AuthorizationUrl, "state");
        var callback = await client.GetAsync($"/oauth/google/callback?code=auth-code&state={Uri.EscapeDataString(state)}");
        Assert.Equal(HttpStatusCode.OK, callback.StatusCode);
    }

    private static async Task ProcessDueJobsAsync(GmailApiFactory factory)
    {
        using var scope = factory.Services.CreateScope();
        var syncService = scope.ServiceProvider.GetRequiredService<IGmailHistorySyncService>();
        await syncService.ProcessDueJobsAsync(CancellationToken.None);
    }

    private async Task EnqueueJobAsync(string firebaseUid)
    {
        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var account = await dbContext.GmailAccounts.SingleAsync(entity => entity.UserId == user.Id);
        var job = await dbContext.SyncJobs.SingleAsync(entity => entity.GmailAccountId == account.Id);
        job.Status = SyncJobStatus.Pending;
        job.LeaseOwner = null;
        job.LeaseExpiresAt = null;
        job.UpdatedAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync();
    }

    private static string GetQueryValue(string url, string key)
    {
        var uri = new Uri(url);
        var query = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries);
        foreach (var pair in query)
        {
            var parts = pair.Split('=', 2);
            if (parts.Length == 2 && Uri.UnescapeDataString(parts[0]) == key)
            {
                return Uri.UnescapeDataString(parts[1]);
            }
        }

        throw new InvalidOperationException($"Query value '{key}' was not found.");
    }

    private AppDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_connectionString)
            .Options;
        return new AppDbContext(options);
    }
}
