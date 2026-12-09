using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using C7N.Engine.Resolvers;

namespace C7N.Engine.Nodes;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum HttpRequestMethods
{
    GET,
    POST,
    PUT,
    DELETE
}

public record HttpRequestNodeParams(
    string Url,
    HttpRequestMethods Method = HttpRequestMethods.GET,
    string? Path = null,
    Dictionary<string, string>? Headers = null,
    Dictionary<string, string>? QueryParameters = null,
    string? Body = null,
    int? Timeout = 30
);

public class HttpRequestNode(string id, string name, HttpRequestNodeParams parameters)
    : Node<HttpRequestNodeParams>(id, name, parameters)
{
    private const int DefaultTimeoutSeconds = 30;
    private const int MaxErrorBodyLength = 500;
    private const string DefaultUserAgent = "C7N/1.0";

    private static readonly HttpClient Client = new(
        new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(2) })
    {
        Timeout = Timeout.InfiniteTimeSpan
    };

    public override async Task<NodeOutput> Execute(Dictionary<string, object?>? input, CancellationToken ct = default)
    {
        var timeoutSeconds = Parameters.Timeout ?? DefaultTimeoutSeconds;
        if (timeoutSeconds <= 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(Parameters.Timeout),
                timeoutSeconds,
                "Timeout must be greater than 0 seconds.");
        }

        var url = BuildUrl(input);
        using var request = new HttpRequestMessage(MapMethod(Parameters.Method), url);

        if (Parameters.Method != HttpRequestMethods.GET)
        {
            request.Content = BuildContent(input);
        }

        ApplyHeaders(request, input);

        using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);
        try
        {
            using var response = await Client.SendAsync(request, linkedCts.Token);
            var rawBody = await response.Content.ReadAsStringAsync(linkedCts.Token);

            if (!response.IsSuccessStatusCode)
            {
                var snippet = rawBody.Length > MaxErrorBodyLength
                    ? $"{rawBody[..MaxErrorBodyLength]}..."
                    : rawBody;

                throw new HttpRequestException(
                    $"HTTP {(int)response.StatusCode} ({response.ReasonPhrase}): {snippet}",
                    inner: null,
                    statusCode: response.StatusCode);
            }

            return BuildOutput(response, rawBody);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested && timeoutCts.IsCancellationRequested)
        {
            throw new TimeoutException($"Request timed out after {timeoutSeconds} seconds.");
        }
    }

    private string BuildUrl(Dictionary<string, object?>? input)
    {
        var baseUrl = TemplateResolver.Resolve(Parameters.Url, input)?.ToString() ?? string.Empty;
        var resolvedPath = Parameters.Path is not null
            ? TemplateResolver.Resolve(Parameters.Path, input)?.ToString()
            : null;

        var finalUrl = string.IsNullOrWhiteSpace(resolvedPath)
            ? baseUrl
            : $"{baseUrl.TrimEnd('/')}/{resolvedPath.TrimStart('/')}";

        if (Parameters.QueryParameters is { Count: > 0 })
        {
            var queryParts = Parameters.QueryParameters.Select(kv =>
            {
                var key = Uri.EscapeDataString(kv.Key);
                var val = Uri.EscapeDataString(TemplateResolver.Resolve(kv.Value, input)?.ToString() ?? string.Empty);
                return $"{key}={val}";
            });

            var separator = finalUrl.Contains('?') ? "&" : "?";
            finalUrl = $"{finalUrl}{separator}{string.Join("&", queryParts)}";
        }

        return finalUrl;
    }

    private HttpContent? BuildContent(Dictionary<string, object?>? input)
    {
        if (string.IsNullOrEmpty(Parameters.Body))
            return null;

        var resolved = TemplateResolver.Resolve(Parameters.Body, input);
        if (resolved is null)
            return null;

        var bodyText = resolved switch
        {
            string s => s,
            JsonElement el => el.GetRawText(),
            _ => JsonSerializer.Serialize(resolved)
        };

        return new StringContent(bodyText, Encoding.UTF8, "application/json");
    }

    private void ApplyHeaders(HttpRequestMessage request, Dictionary<string, object?>? input)
    {
        if (Parameters.Headers is not null)
        {
            foreach (var (key, rawValue) in Parameters.Headers)
            {
                var resolvedValue = TemplateResolver.Resolve(rawValue, input)?.ToString() ?? string.Empty;

                if (!request.Headers.TryAddWithoutValidation(key, resolvedValue) && request.Content is not null)
                {
                    request.Content.Headers.Remove(key);
                    request.Content.Headers.TryAddWithoutValidation(key, resolvedValue);
                }
            }
        }

        if (!request.Headers.Contains("User-Agent"))
        {
            request.Headers.TryAddWithoutValidation("User-Agent", DefaultUserAgent);
        }
    }

    private static NodeOutput BuildOutput(HttpResponseMessage response, string rawBody)
    {
        var headers = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

        foreach (var header in response.Headers)
            headers[header.Key] = header.Value.ToArray();

        foreach (var header in response.Content.Headers)
            headers[header.Key] = header.Value.ToArray();

        object? parsedBody = rawBody;
        if (!string.IsNullOrWhiteSpace(rawBody))
        {
            try
            {
                using var doc = JsonDocument.Parse(rawBody);
                parsedBody = doc.RootElement.Clone();
            }
            catch (JsonException) { }
        }

        var output = new Dictionary<string, object?>
        {
            ["statusCode"] = (int)response.StatusCode,
            ["headers"] = headers,
            ["body"] = parsedBody
        };

        return new NodeOutput(output, "main");
    }

    private static HttpMethod MapMethod(HttpRequestMethods method) => method switch
    {
        HttpRequestMethods.GET => HttpMethod.Get,
        HttpRequestMethods.POST => HttpMethod.Post,
        HttpRequestMethods.PUT => HttpMethod.Put,
        HttpRequestMethods.DELETE => HttpMethod.Delete,
        _ => throw new ArgumentOutOfRangeException(nameof(method), method, "Unsupported HTTP method.")
    };
}