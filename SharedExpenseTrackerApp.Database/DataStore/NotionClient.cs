using System.Globalization;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace SharedExpenseTrackerApp.Database.DataStore;

public sealed class NotionClient : IDisposable
{
    private const string BaseApiUrl = "https://api.notion.com/v1/";

    private readonly HttpClient httpClient;
    private readonly bool ownsHttpClient;

    public NotionClient(NotionOptions options, HttpClient? httpClient = null)
    {
        options.Validate();

        if (httpClient is not null)
        {
            this.httpClient = httpClient;
            ownsHttpClient = false;
        }
        else
        {
            var handler = new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(2) };
            this.httpClient = new HttpClient(handler);
            ownsHttpClient = true;
        }

        if (this.httpClient.BaseAddress is null)
            this.httpClient.BaseAddress = new Uri(BaseApiUrl);

        this.httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", options.ApiKey);
        this.httpClient.DefaultRequestHeaders.Remove("Notion-Version");
        this.httpClient.DefaultRequestHeaders.Add("Notion-Version", options.ApiVersion);
    }

    public async Task<List<JsonElement>> QueryAllAsync(string databaseId, object? filter = null, CancellationToken ct = default)
    {
        var results = new List<JsonElement>();
        string? nextCursor = null;

        do
        {
            var body = new Dictionary<string, object>();
            if (filter is not null)
                body["filter"] = filter;
            if (!string.IsNullOrEmpty(nextCursor))
                body["start_cursor"] = nextCursor;

            using var doc = await SendJsonAsync(HttpMethod.Post, $"databases/{databaseId}/query", body, ct);
            var root = doc.RootElement;

            if (root.TryGetProperty("results", out var pageArray) && pageArray.ValueKind == JsonValueKind.Array)
            {
                foreach (var page in pageArray.EnumerateArray())
                    results.Add(page.Clone());
            }

            nextCursor = root.TryGetProperty("has_more", out var hasMore)
                         && hasMore.GetBoolean()
                         && root.TryGetProperty("next_cursor", out var cursor)
                         && cursor.ValueKind == JsonValueKind.String
                ? cursor.GetString()
                : null;
        } while (!string.IsNullOrEmpty(nextCursor));

        return results;
    }

    public async Task<string> CreatePageAsync(string databaseId, Dictionary<string, object?> properties, CancellationToken ct = default)
    {
        var payload = new Dictionary<string, object>
        {
            ["parent"] = new Dictionary<string, string> { ["database_id"] = databaseId },
            ["properties"] = properties
        };

        using var doc = await SendJsonAsync(HttpMethod.Post, "pages", payload, ct);
        return doc.RootElement.GetProperty("id").GetString() ?? string.Empty;
    }

    public async Task UpdatePageAsync(string pageId, Dictionary<string, object?> properties, CancellationToken ct = default)
    {
        var payload = new Dictionary<string, object> { ["properties"] = properties };
        using var _ = await SendJsonAsync(HttpMethod.Patch, $"pages/{pageId}", payload, ct);
    }

    public async Task ArchivePageAsync(string pageId, CancellationToken ct = default)
    {
        var payload = new Dictionary<string, object> { ["archived"] = true };
        using var _ = await SendJsonAsync(HttpMethod.Patch, $"pages/{pageId}", payload, ct);
    }

    public static Dictionary<string, object> TitleProp(string? value) =>
        new()
        {
            ["title"] = string.IsNullOrEmpty(value)
                ? Array.Empty<object>()
                : new object[] { new Dictionary<string, object> { ["text"] = new Dictionary<string, string> { ["content"] = value } } }
        };

    public static Dictionary<string, object> TextProp(string? value) =>
        new()
        {
            ["rich_text"] = string.IsNullOrEmpty(value)
                ? Array.Empty<object>()
                : new object[] { new Dictionary<string, object> { ["text"] = new Dictionary<string, string> { ["content"] = value } } }
        };

    public static Dictionary<string, object?> NumberProp(decimal? value) =>
        new() { ["number"] = value };

    public static Dictionary<string, object> CheckboxProp(bool value) =>
        new() { ["checkbox"] = value };

    public static Dictionary<string, object?> DateProp(DateTime? value) =>
        new()
        {
            ["date"] = value.HasValue
                ? new Dictionary<string, string> { ["start"] = value.Value.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture) }
                : null
        };

    public static object NumberEqualsFilter(string property, long value) =>
        new Dictionary<string, object>
        {
            ["property"] = property,
            ["number"] = new Dictionary<string, long> { ["equals"] = value }
        };

    public static object TextEqualsFilter(string property, string value) =>
        new Dictionary<string, object>
        {
            ["property"] = property,
            ["rich_text"] = new Dictionary<string, string> { ["equals"] = value }
        };

    public static object AndFilter(params object[] filters) =>
        new Dictionary<string, object> { ["and"] = filters };

    public static string GetPageId(JsonElement page) =>
        page.GetProperty("id").GetString() ?? string.Empty;

    public static string GetString(JsonElement page, string propertyName)
    {
        if (!TryGetProperty(page, propertyName, out var prop))
            return string.Empty;

        if (prop.TryGetProperty("title", out var titleArr) && titleArr.ValueKind == JsonValueKind.Array)
            return JoinPlainText(titleArr);

        if (prop.TryGetProperty("rich_text", out var textArr) && textArr.ValueKind == JsonValueKind.Array)
            return JoinPlainText(textArr);

        if (prop.TryGetProperty("select", out var selectObj) && selectObj.ValueKind == JsonValueKind.Object
            && selectObj.TryGetProperty("name", out var nameProp))
            return nameProp.GetString() ?? string.Empty;

        return string.Empty;
    }

    public static long GetInt64(JsonElement page, string propertyName) =>
        TryGetDecimal(page, propertyName, out var value) ? Convert.ToInt64(Math.Truncate(value)) : 0L;

    public static long? GetNullableInt64(JsonElement page, string propertyName) =>
        TryGetDecimal(page, propertyName, out var value) ? Convert.ToInt64(Math.Truncate(value)) : null;

    public static decimal GetDecimal(JsonElement page, string propertyName) =>
        TryGetDecimal(page, propertyName, out var value) ? value : 0m;

    public static bool GetBool(JsonElement page, string propertyName) =>
        TryGetProperty(page, propertyName, out var prop)
        && prop.TryGetProperty("checkbox", out var cb)
        && cb.ValueKind == JsonValueKind.True;

    public static DateTime GetDateTime(JsonElement page, string propertyName) =>
        GetNullableDateTime(page, propertyName) ?? DateTime.UtcNow;

    public static DateTime? GetNullableDateTime(JsonElement page, string propertyName)
    {
        if (!TryGetProperty(page, propertyName, out var prop)
            || !prop.TryGetProperty("date", out var dateObj)
            || dateObj.ValueKind != JsonValueKind.Object
            || !dateObj.TryGetProperty("start", out var startProp)
            || startProp.ValueKind != JsonValueKind.String)
        {
            return null;
        }

        var raw = startProp.GetString();
        return DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed)
            ? parsed
            : null;
    }

    public void Dispose()
    {
        if (ownsHttpClient)
            httpClient.Dispose();
    }

    private async Task<JsonDocument> SendJsonAsync(HttpMethod method, string relativeUrl, object body, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(method, relativeUrl)
        {
            Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json")
        };

        using var response = await httpClient.SendAsync(request, ct);
        var content = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
        {
            var detail = ExtractNotionErrorDetail(content);
            throw new HttpRequestException($"Notion API {method} {relativeUrl} failed with status {(int)response.StatusCode}{detail}");
        }

        return JsonDocument.Parse(content);
    }

    private static string ExtractNotionErrorDetail(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
            return ".";

        try
        {
            using var doc = JsonDocument.Parse(content);
            var root = doc.RootElement;
            var code = root.TryGetProperty("code", out var c) && c.ValueKind == JsonValueKind.String ? c.GetString() : null;
            var message = root.TryGetProperty("message", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null;
            if (!string.IsNullOrEmpty(code) || !string.IsNullOrEmpty(message))
                return $" ({code}): {message}";
        }
        catch (JsonException)
        {
            // Fall through to generic suffix when response body is not JSON.
        }

        return ".";
    }

    private static bool TryGetProperty(JsonElement page, string propertyName, out JsonElement prop)
    {
        prop = default;
        return page.TryGetProperty("properties", out var props)
               && props.ValueKind == JsonValueKind.Object
               && props.TryGetProperty(propertyName, out prop);
    }

    private static bool TryGetDecimal(JsonElement page, string propertyName, out decimal value)
    {
        value = 0m;
        if (!TryGetProperty(page, propertyName, out var prop)
            || !prop.TryGetProperty("number", out var num)
            || num.ValueKind != JsonValueKind.Number)
        {
            return false;
        }

        value = num.GetDecimal();
        return true;
    }

    private static string JoinPlainText(JsonElement richTextArray)
    {
        var sb = new StringBuilder();
        foreach (var item in richTextArray.EnumerateArray())
        {
            if (item.TryGetProperty("plain_text", out var plain) && plain.ValueKind == JsonValueKind.String)
                sb.Append(plain.GetString());
            else if (item.TryGetProperty("text", out var textObj)
                     && textObj.TryGetProperty("content", out var content)
                     && content.ValueKind == JsonValueKind.String)
                sb.Append(content.GetString());
        }

        return sb.ToString();
    }
}
