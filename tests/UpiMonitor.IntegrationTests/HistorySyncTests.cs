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
public sealed class HistorySyncTests : IAsyncLifetime
{
    private readonly string _connectionString = PostgresTestEnvironment.RequireConnectionString();

    public async Task InitializeAsync()
    {
        await PostgresTestEnvironment.MigrateAsync();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task Initial_sync_persists_lookback_metadata_and_commits_checkpoint()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new GmailApiFactory(_connectionString);
        factory.Google.Email = $"{firebaseUid}@example.com";
        factory.Google.Subject = firebaseUid;
        factory.Gmail.LookbackMessageIds.Add("msg-lookback");
        factory.Gmail.Messages["msg-lookback"] = new GmailMessageMetadata(
            "msg-lookback",
            "thread-lookback",
            DateTimeOffset.UtcNow,
            "HDFC Bank <alerts@hdfcbank.net>",
            "UPI txn alert");
        factory.Gmail.Contents["msg-lookback"] = new GmailMessageContent(
            "msg-lookback",
            "thread-lookback",
            DateTimeOffset.UtcNow,
            "HDFC Bank <alerts@hdfcbank.net>",
            "UPI txn alert",
            "Dear Customer, Rs.86.00 is successfully credited to your account **2732 by VPA sender@upi TEST USER on 20-03-26. Your UPI transaction reference number is 607849761732.");
        using var client = CreateAuthenticatedClient(factory, "history-initial", firebaseUid);
        await ConnectGmailAsync(client);

        await ProcessDueJobsAsync(factory);

        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var account = await dbContext.GmailAccounts.SingleAsync(entity => entity.UserId == user.Id);
        var message = await dbContext.IngestedMessages.SingleAsync(entity => entity.GmailAccountId == account.Id);
        var job = await dbContext.SyncJobs.SingleAsync(entity => entity.GmailAccountId == account.Id);

        Assert.Equal("history-2", account.LastHistoryId);
        Assert.Equal("succeeded", account.LastSyncStatus);
        Assert.NotNull(account.LastSuccessfulSyncAt);
        Assert.Equal(SyncJobStatus.Succeeded, job.Status);
        Assert.Equal("msg-lookback", message.GmailMessageId);
        Assert.Equal("hdfcbank.net", message.SenderDomain);
        Assert.Equal(GmailMessageFingerprint.Hash("UPI txn alert"), message.SubjectFingerprint);
        Assert.Equal(MessageClassification.Transaction, message.Classification);
        Assert.Equal(MessageProcessingStatus.Parsed, message.ProcessingStatus);
        Assert.Equal("hdfc-upi-email", message.ParserName);
        Assert.Equal("1.0.0", message.ParserVersion);
        var transaction = await dbContext.Transactions.SingleAsync(entity => entity.UserId == user.Id);
        var transactionEvent = await dbContext.TransactionEvents.SingleAsync(entity => entity.SourceMessageId == message.Id);
        Assert.Equal(86.00m, transaction.Amount);
        Assert.Equal(TransactionDirection.Credit, transaction.Direction);
        Assert.Equal(TransactionStatus.Success, transaction.CurrentStatus);
        Assert.Equal("607849761732", transaction.UtrReference);
        Assert.Equal("HDFC Bank", transaction.BankName);
        Assert.NotNull(transaction.CounterpartyUpiIdEncrypted);
        Assert.Equal(transaction.Id, transactionEvent.TransactionId);
        Assert.True(factory.Gmail.MessageListCount > 0);
        Assert.True(factory.Gmail.HistoryListCount > 0);
    }

    [Fact]
    public async Task Incremental_history_sync_is_idempotent_for_duplicate_messages()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new GmailApiFactory(_connectionString);
        factory.Google.Email = $"{firebaseUid}@example.com";
        factory.Google.Subject = firebaseUid;
        using var client = CreateAuthenticatedClient(factory, "history-incremental", firebaseUid);
        await ConnectGmailAsync(client);
        await ProcessDueJobsAsync(factory);

        factory.Gmail.HistoryMessageIds.Add("msg-new");
        factory.Gmail.HistoryMessageIds.Add("msg-new");
        await EnqueueJobAsync(firebaseUid);
        await ProcessDueJobsAsync(factory);
        await EnqueueJobAsync(firebaseUid);
        await ProcessDueJobsAsync(factory);

        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var account = await dbContext.GmailAccounts.SingleAsync(entity => entity.UserId == user.Id);
        var messages = await dbContext.IngestedMessages.Where(entity => entity.GmailAccountId == account.Id).ToListAsync();

        Assert.Single(messages);
        Assert.Equal("msg-new", messages[0].GmailMessageId);
        Assert.Equal("history-2", account.LastHistoryId);
    }

    [Fact]
    public async Task Expired_history_recovers_with_bounded_lookback()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new GmailApiFactory(_connectionString);
        factory.Google.Email = $"{firebaseUid}@example.com";
        factory.Google.Subject = firebaseUid;
        using var client = CreateAuthenticatedClient(factory, "history-expired", firebaseUid);
        await ConnectGmailAsync(client);
        await ProcessDueJobsAsync(factory);

        factory.Gmail.HistoryExpired = true;
        factory.Gmail.LookbackMessageIds.Add("msg-recovered");
        factory.Gmail.ProfileHistoryId = "history-recovered";
        await EnqueueJobAsync(firebaseUid);
        await ProcessDueJobsAsync(factory);

        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var account = await dbContext.GmailAccounts.SingleAsync(entity => entity.UserId == user.Id);
        var message = await dbContext.IngestedMessages.SingleAsync(entity => entity.GmailAccountId == account.Id);

        Assert.Equal("msg-recovered", message.GmailMessageId);
        Assert.Equal("history-recovered", account.LastHistoryId);
        Assert.Equal("succeeded", account.LastSyncStatus);
    }

    [Fact]
    public async Task History_pagination_ingests_every_page_before_checkpoint()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new GmailApiFactory(_connectionString);
        factory.Google.Email = $"{firebaseUid}@example.com";
        factory.Google.Subject = firebaseUid;
        using var client = CreateAuthenticatedClient(factory, "history-page", firebaseUid);
        await ConnectGmailAsync(client);
        await ProcessDueJobsAsync(factory);

        factory.Gmail.PaginateHistory = true;
        factory.Gmail.HistoryMessageIds.Add("msg-page-1");
        factory.Gmail.HistoryMessageIds.Add("msg-page-2");
        await EnqueueJobAsync(firebaseUid);
        await ProcessDueJobsAsync(factory);

        await using var dbContext = CreateContext();
        var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var account = await dbContext.GmailAccounts.SingleAsync(entity => entity.UserId == user.Id);
        var messageIds = await dbContext.IngestedMessages
            .Where(entity => entity.GmailAccountId == account.Id)
            .Select(entity => entity.GmailMessageId)
            .ToListAsync();

        Assert.Contains("msg-page-1", messageIds);
        Assert.Contains("msg-page-2", messageIds);
        Assert.Equal("history-2", account.LastHistoryId);
        Assert.True(factory.Gmail.HistoryListCount >= 2);
    }

    [Fact]
    public async Task Lookback_retry_skips_messages_already_ingested()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new GmailApiFactory(_connectionString);
        factory.Google.Email = $"{firebaseUid}@example.com";
        factory.Google.Subject = firebaseUid;
        factory.Gmail.LookbackMessageIds.Add("msg-kept");
        using var client = CreateAuthenticatedClient(factory, "history-skip", firebaseUid);
        await ConnectGmailAsync(client);
        await ProcessDueJobsAsync(factory);

        var metadataGetsAfterFirstSync = factory.Gmail.MetadataGetCount;
        Assert.True(metadataGetsAfterFirstSync > 0);

        await using (var dbContext = CreateContext())
        {
            var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
            var account = await dbContext.GmailAccounts.SingleAsync(entity => entity.UserId == user.Id);
            account.LastSuccessfulSyncAt = null;
            account.LastSyncStatus = "failed";
            var job = await dbContext.SyncJobs.SingleAsync(entity => entity.GmailAccountId == account.Id);
            job.Status = SyncJobStatus.Pending;
            job.LeaseOwner = null;
            job.LeaseExpiresAt = null;
            job.UpdatedAt = DateTimeOffset.UtcNow;
            await dbContext.SaveChangesAsync();
        }

        await ProcessDueJobsAsync(factory);

        await using var verifyContext = CreateContext();
        var verifyUser = await verifyContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var verifyAccount = await verifyContext.GmailAccounts.SingleAsync(entity => entity.UserId == verifyUser.Id);
        var messages = await verifyContext.IngestedMessages
            .Where(entity => entity.GmailAccountId == verifyAccount.Id)
            .ToListAsync();

        Assert.Single(messages);
        Assert.Equal("msg-kept", messages[0].GmailMessageId);
        Assert.Equal("succeeded", verifyAccount.LastSyncStatus);
        Assert.Equal(metadataGetsAfterFirstSync, factory.Gmail.MetadataGetCount);
        Assert.True(factory.Gmail.MessageListCount >= 2);
    }

    [Fact]
    public async Task Reconciliation_enqueues_stale_connected_accounts()
    {
        var firebaseUid = $"uid-{Guid.NewGuid():N}";
        using var factory = new GmailApiFactory(_connectionString);
        factory.Google.Email = $"{firebaseUid}@example.com";
        factory.Google.Subject = firebaseUid;
        using var client = CreateAuthenticatedClient(factory, "history-reconcile", firebaseUid);
        await ConnectGmailAsync(client);
        await ProcessDueJobsAsync(factory);

        await using (var dbContext = CreateContext())
        {
            var user = await dbContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
            var account = await dbContext.GmailAccounts.SingleAsync(entity => entity.UserId == user.Id);
            account.LastSuccessfulSyncAt = DateTimeOffset.UtcNow.AddHours(-2);
            var job = await dbContext.SyncJobs.SingleAsync(entity => entity.GmailAccountId == account.Id);
            job.Status = SyncJobStatus.Succeeded;
            await dbContext.SaveChangesAsync();
        }

        using (var scope = factory.Services.CreateScope())
        {
            var syncService = scope.ServiceProvider.GetRequiredService<IGmailHistorySyncService>();
            var enqueued = await syncService.EnqueueReconciliationJobsAsync(CancellationToken.None);
            Assert.True(enqueued > 0);
        }

        await using var verifyContext = CreateContext();
        var verifyUser = await verifyContext.Users.SingleAsync(entity => entity.FirebaseUid == firebaseUid);
        var verifyAccount = await verifyContext.GmailAccounts.SingleAsync(entity => entity.UserId == verifyUser.Id);
        var verifyJob = await verifyContext.SyncJobs.SingleAsync(entity => entity.GmailAccountId == verifyAccount.Id);
        Assert.Equal(SyncJobStatus.Pending, verifyJob.Status);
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
