using System.Net;
using System.Net.Http.Headers;

namespace FTM.Lib.Feeds;

public static class FeedHttpClient
{
    public record ReadStringResult(bool ContentHasChanged, string Content, string? ETag);

    private const string ETagHeader = "ETag";
    private const int MaxErrorBodyLength = 300;
    private static readonly string[] DiagnosticHeaders = ["Server", "cf-mitigated", "cf-ray", "Content-Type"];

    public static async Task<ReadStringResult> ReadString(
        Uri url, HttpClient httpClient, string? etag, CancellationToken cancellationToken)
    {
        if (!IsValidETag(etag))
        {
            etag = null;
        }

        using var request = CreateRequest(url, etag);
        using var response = await httpClient.SendAsync(request, cancellationToken);

        var newEtag = GetETag(response.Headers);

        if (response.StatusCode == HttpStatusCode.NotModified)
        {
            return new ReadStringResult(false, string.Empty, newEtag);
        }

        if (!response.IsSuccessStatusCode)
        {
            var details = await GetErrorDetails(response, etag, cancellationToken);
            throw new HttpRequestException(details, inner: null, response.StatusCode);
        }

        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        return new ReadStringResult(true, content, newEtag);

        static string? GetETag(HttpHeaders headers)
        {
            return headers.TryGetValues(ETagHeader, out var values)
                ? values.FirstOrDefault()
                : null;
        }
    }

    private static async Task<string> GetErrorDetails(
        HttpResponseMessage response, string? etag, CancellationToken cancellationToken)
    {
        var headers = DiagnosticHeaders
            .Select(name => $"{name}: {GetHeaderValue(response, name) ?? "-"}");

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        body = body.ReplaceLineEndings(" ").Trim();
        if (body.Length > MaxErrorBodyLength)
        {
            body = body[..MaxErrorBodyLength];
        }

        return $"HTTP {(int)response.StatusCode} ({response.StatusCode}), " +
               $"request URI: {response.RequestMessage?.RequestUri}, " +
               $"sent ETag: {etag ?? "-"}, " +
               $"{string.Join(", ", headers)}, " +
               $"body: {body}";
    }

    private static string? GetHeaderValue(HttpResponseMessage response, string name)
    {
        if (response.Headers.TryGetValues(name, out var values)
            || response.Content.Headers.TryGetValues(name, out values))
        {
            return string.Join(",", values);
        }

        return null;
    }

    private static HttpRequestMessage CreateRequest(Uri url, string? etag)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.IfNoneMatch.TryParseAdd(etag);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/xml"));
        request.Headers.ConnectionClose = true;

        return request;
    }

    internal static bool IsValidETag(string? etag)
        => EntityTagHeaderValue.TryParse(etag, out _);
}