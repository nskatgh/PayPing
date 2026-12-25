using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using UpiMonitor.Application.Abstractions;
using UpiMonitor.Application.Gmail;

namespace UpiMonitor.Infrastructure.Gmail;

internal sealed class GmailApiHttpClient : IGmailApiClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<GmailApiHttpClient> _logger;

    public GmailApiHttpClient(HttpClient httpClient, ILogger<GmailApiHttpClient> logger)
    {
        _httpClient = httpClient;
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

        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Gmail watch request failed with status {StatusCode}.", (int)response.StatusCode);
            if ((int)response.StatusCode == 401)
            {
                throw new GmailCredentialRevokedException();
            }

            throw new GmailApiException();
        }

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
        using var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("Gmail stop request failed with status {StatusCode}.", (int)response.StatusCode);
            throw new GmailApiException();
        }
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
