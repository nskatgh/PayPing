using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Gmail;

namespace UpiMonitor.Infrastructure.Gmail;

internal sealed class GmailApiHttpClient : IGmailApiClient
{
    private const int WatchQuotaUnits = 100;
    private const int StopQuotaUnits = 50;
    private const int ProfileQuotaUnits = 1;
    private const int HistoryListQuotaUnits = 2;
    private const int MessageListQuotaUnits = 5;
    private const int MessageMetadataQuotaUnits = 20;
    private const int MessageFullQuotaUnits = 60;

    private readonly HttpClient _httpClient;
    private readonly GmailQuotaLimiter _quotaLimiter;
    private readonly ILogger<GmailApiHttpClient> _logger;

    public GmailApiHttpClient(
        HttpClient httpClient,
        GmailQuotaLimiter quotaLimiter,
        ILogger<GmailApiHttpClient> logger)
    {
        _httpClient = httpClient;
        _quotaLimiter = quotaLimiter;
        _logger = logger;
    }

    public async Task<GmailWatchResult> WatchAsync(
        string accessToken,
        string topicName,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://gmail.googleapis.com/gmail/v1/users/me/watch");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Content = JsonContent.Create(new { topicName });

        using var response = await SendAsync(request, "watch", WatchQuotaUnits, cancellationToken).ConfigureAwait(false);
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var historyId = ReadString(document.RootElement, "historyId");
        var expiration = ReadString(document.RootElement, "expiration");
        if (string.IsNullOrWhiteSpace(historyId)
            || string.IsNullOrWhiteSpace(expiration)
            || !long.TryParse(expiration, out var expirationMs))
        {
            throw new GmailApiException();
        }

        return new GmailWatchResult(historyId, DateTimeOffset.FromUnixTimeMilliseconds(expirationMs));
    }

    public async Task StopWatchAsync(string accessToken, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://gmail.googleapis.com/gmail/v1/users/me/stop");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Content = new ByteArrayContent([]);
        await _quotaLimiter.WaitAsync(StopQuotaUnits, cancellationToken).ConfigureAwait(false);
        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            await ThrowUnsuccessfulAsync(response, "stop", cancellationToken).ConfigureAwait(false);
        }
    }

    public async Task<GmailProfile> GetProfileAsync(string accessToken, CancellationToken cancellationToken)
    {
        using var request = CreateGet("https://gmail.googleapis.com/gmail/v1/users/me/profile", accessToken);
        using var response = await SendAsync(request, "profile", ProfileQuotaUnits, cancellationToken).ConfigureAwait(false);
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var emailAddress = ReadString(document.RootElement, "emailAddress");
        var historyId = ReadString(document.RootElement, "historyId");
        if (string.IsNullOrWhiteSpace(emailAddress) || string.IsNullOrWhiteSpace(historyId))
        {
            throw new GmailApiException();
        }

        return new GmailProfile(emailAddress, historyId);
    }

    public async Task<GmailHistoryPage> ListHistoryAsync(
        string accessToken,
        string startHistoryId,
        string? pageToken,
        CancellationToken cancellationToken)
    {
        var url = new StringBuilder("https://gmail.googleapis.com/gmail/v1/users/me/history?startHistoryId=")
            .Append(Uri.EscapeDataString(startHistoryId))
            .Append("&historyTypes=messageAdded");
        if (!string.IsNullOrWhiteSpace(pageToken))
        {
            url.Append("&pageToken=").Append(Uri.EscapeDataString(pageToken));
        }

        using var request = CreateGet(url.ToString(), accessToken);
        await _quotaLimiter.WaitAsync(HistoryListQuotaUnits, cancellationToken).ConfigureAwait(false);
        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            throw new GmailHistoryExpiredException();
        }

        await EnsureSuccessAsync(response, "history", cancellationToken).ConfigureAwait(false);
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var historyId = ReadString(document.RootElement, "historyId");
        if (string.IsNullOrWhiteSpace(historyId))
        {
            throw new GmailApiException();
        }

        return new GmailHistoryPage(
            ReadAddedMessageIds(document.RootElement),
            ReadString(document.RootElement, "nextPageToken"),
            historyId);
    }

    public async Task<GmailMessageListPage> ListMessagesAsync(
        string accessToken,
        string query,
        string? pageToken,
        CancellationToken cancellationToken)
    {
        var url = new StringBuilder("https://gmail.googleapis.com/gmail/v1/users/me/messages?maxResults=100&q=")
            .Append(Uri.EscapeDataString(query));
        if (!string.IsNullOrWhiteSpace(pageToken))
        {
            url.Append("&pageToken=").Append(Uri.EscapeDataString(pageToken));
        }

        using var request = CreateGet(url.ToString(), accessToken);
        using var response = await SendAsync(request, "messages.list", MessageListQuotaUnits, cancellationToken).ConfigureAwait(false);
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return new GmailMessageListPage(
            ReadMessageIds(document.RootElement),
            ReadString(document.RootElement, "nextPageToken"));
    }

    public async Task<GmailMessageMetadata?> GetMessageMetadataAsync(
        string accessToken,
        string messageId,
        CancellationToken cancellationToken)
    {
        var url = "https://gmail.googleapis.com/gmail/v1/users/me/messages/"
            + Uri.EscapeDataString(messageId)
            + "?format=metadata&metadataHeaders=From&metadataHeaders=Subject&metadataHeaders=Date";
        using var request = CreateGet(url, accessToken);
        await _quotaLimiter.WaitAsync(MessageMetadataQuotaUnits, cancellationToken).ConfigureAwait(false);
        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        await EnsureSuccessAsync(response, "messages.get", cancellationToken).ConfigureAwait(false);
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var id = ReadString(document.RootElement, "id") ?? messageId;
        DateTimeOffset? internalDate = null;
        var internalDateRaw = ReadString(document.RootElement, "internalDate");
        if (!string.IsNullOrWhiteSpace(internalDateRaw) && long.TryParse(internalDateRaw, out var internalDateMs))
        {
            internalDate = DateTimeOffset.FromUnixTimeMilliseconds(internalDateMs);
        }

        return new GmailMessageMetadata(
            id,
            ReadString(document.RootElement, "threadId"),
            internalDate,
            ReadHeader(document.RootElement, "From"),
            ReadHeader(document.RootElement, "Subject"));
    }

    public async Task<GmailMessageContent?> GetMessageContentAsync(
        string accessToken,
        string messageId,
        CancellationToken cancellationToken)
    {
        var url = "https://gmail.googleapis.com/gmail/v1/users/me/messages/"
            + Uri.EscapeDataString(messageId)
            + "?format=full";
        using var request = CreateGet(url, accessToken);
        await _quotaLimiter.WaitAsync(MessageFullQuotaUnits, cancellationToken).ConfigureAwait(false);
        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        await EnsureSuccessAsync(response, "messages.get", cancellationToken).ConfigureAwait(false);
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var id = ReadString(document.RootElement, "id") ?? messageId;
        DateTimeOffset? internalDate = null;
        var internalDateRaw = ReadString(document.RootElement, "internalDate");
        if (!string.IsNullOrWhiteSpace(internalDateRaw) && long.TryParse(internalDateRaw, out var internalDateMs))
        {
            internalDate = DateTimeOffset.FromUnixTimeMilliseconds(internalDateMs);
        }

        return new GmailMessageContent(
            id,
            ReadString(document.RootElement, "threadId"),
            internalDate,
            ReadHeader(document.RootElement, "From"),
            ReadHeader(document.RootElement, "Subject"),
            GmailMimeTextExtractor.Extract(document.RootElement));
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        string operation,
        int quotaUnits,
        CancellationToken cancellationToken)
    {
        await _quotaLimiter.WaitAsync(quotaUnits, cancellationToken).ConfigureAwait(false);
        var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        try
        {
            await EnsureSuccessAsync(response, operation, cancellationToken).ConfigureAwait(false);
            return response;
        }
        catch
        {
            response.Dispose();
            throw;
        }
    }

    private async Task EnsureSuccessAsync(
        HttpResponseMessage response,
        string operation,
        CancellationToken cancellationToken)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        await ThrowUnsuccessfulAsync(response, operation, cancellationToken).ConfigureAwait(false);
    }

    private async Task ThrowUnsuccessfulAsync(
        HttpResponseMessage response,
        string operation,
        CancellationToken cancellationToken)
    {
        var reason = await ReadErrorReasonAsync(response, cancellationToken).ConfigureAwait(false);
        _logger.LogWarning(
            "Gmail {Operation} request failed with status {StatusCode} and reason {GoogleReason}.",
            operation,
            (int)response.StatusCode,
            reason);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            throw new GmailCredentialRevokedException();
        }

        if (response.StatusCode == HttpStatusCode.Forbidden && IsQuotaReason(reason))
        {
            throw new GmailQuotaExceededException();
        }

        throw new GmailApiException();
    }

    private static async Task<string> ReadErrorReasonAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(body))
            {
                return "unknown";
            }

            using var document = JsonDocument.Parse(body);
            if (document.RootElement.TryGetProperty("error", out var error))
            {
                if (error.TryGetProperty("errors", out var errors)
                    && errors.ValueKind == JsonValueKind.Array
                    && errors.GetArrayLength() > 0
                    && errors[0].TryGetProperty("reason", out var nestedReason)
                    && nestedReason.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(nestedReason.GetString()))
                {
                    return nestedReason.GetString()!;
                }

                if (error.TryGetProperty("status", out var status)
                    && status.ValueKind == JsonValueKind.String
                    && !string.IsNullOrWhiteSpace(status.GetString()))
                {
                    return status.GetString()!;
                }
            }
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            // Fall through when Google does not return a JSON error body.
        }

        return "unknown";
    }

    private static bool IsQuotaReason(string reason)
    {
        return reason.Equals("rateLimitExceeded", StringComparison.OrdinalIgnoreCase)
            || reason.Equals("userRateLimitExceeded", StringComparison.OrdinalIgnoreCase)
            || reason.Equals("dailyLimitExceeded", StringComparison.OrdinalIgnoreCase)
            || reason.Equals("quotaExceeded", StringComparison.OrdinalIgnoreCase)
            || reason.Equals("RESOURCE_EXHAUSTED", StringComparison.OrdinalIgnoreCase);
    }

    private static HttpRequestMessage CreateGet(string url, string accessToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return request;
    }

    private static IReadOnlyList<string> ReadAddedMessageIds(JsonElement root)
    {
        var ids = new List<string>();
        if (!root.TryGetProperty("history", out var history) || history.ValueKind != JsonValueKind.Array)
        {
            return ids;
        }

        foreach (var record in history.EnumerateArray())
        {
            if (!record.TryGetProperty("messagesAdded", out var added) || added.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var item in added.EnumerateArray())
            {
                if (!item.TryGetProperty("message", out var message))
                {
                    continue;
                }

                var id = ReadString(message, "id");
                if (!string.IsNullOrWhiteSpace(id) && !ids.Contains(id, StringComparer.Ordinal))
                {
                    ids.Add(id);
                }
            }
        }

        return ids;
    }

    private static IReadOnlyList<string> ReadMessageIds(JsonElement root)
    {
        var ids = new List<string>();
        if (!root.TryGetProperty("messages", out var messages) || messages.ValueKind != JsonValueKind.Array)
        {
            return ids;
        }

        foreach (var message in messages.EnumerateArray())
        {
            var id = ReadString(message, "id");
            if (!string.IsNullOrWhiteSpace(id))
            {
                ids.Add(id);
            }
        }

        return ids;
    }

    private static string? ReadHeader(JsonElement root, string headerName)
    {
        if (!root.TryGetProperty("payload", out var payload)
            || !payload.TryGetProperty("headers", out var headers)
            || headers.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var header in headers.EnumerateArray())
        {
            var name = ReadString(header, "name");
            if (string.Equals(name, headerName, StringComparison.OrdinalIgnoreCase))
            {
                return ReadString(header, "value");
            }
        }

        return null;
    }

    private static string? ReadString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var property))
        {
            return null;
        }

        return property.ValueKind switch
        {
            JsonValueKind.String => property.GetString(),
            JsonValueKind.Number => property.GetRawText(),
            _ => null
        };
    }
}
