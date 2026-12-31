using System.Net;
using Microsoft.Extensions.Http.Resilience;
using Polly;
using Polly.Retry;

namespace FTM.Lib;

public static class HttpClientProvider
{
    private const string UserAgent = "FeedToMastodonBot/1.0";
    private const long MaxResponseSizeInBytes = 20 * 1024 * 1024;

    public static HttpClient CreateHttpClient(TimeSpan? delay = null)
    {
        delay ??= Config.HttpClientRetryDelay;

        var options = new HttpRetryStrategyOptions
        {
            BackoffType = DelayBackoffType.Exponential,
            Delay = delay.Value,
            MaxRetryAttempts = 3,
            UseJitter = true,
            ShouldHandle = ShouldHandle,
            ShouldRetryAfterHeader = false
        };

        var retryPipeline = new ResiliencePipelineBuilder<HttpResponseMessage>()
            .AddRetry(options)
            .Build();

        var resilienceHandler = new ResilienceHandler(retryPipeline)
        {
            InnerHandler = new SocketsHttpHandler
            {
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
                UseCookies = false
            }
        };

        var httpClient = new HttpClient(resilienceHandler)
        {
            MaxResponseContentBufferSize = MaxResponseSizeInBytes
        };
        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(UserAgent);
        return httpClient;
    }

    private static ValueTask<bool> ShouldHandle(RetryPredicateArguments<HttpResponseMessage> arg)
    {
        var code = arg.Outcome.Result?.StatusCode;
        if (code is null)
        {
            return ValueTask.FromResult(false);
        }

        var shouldHandle = code >= HttpStatusCode.InternalServerError;
        return ValueTask.FromResult(shouldHandle);
    }
}