using System.Net;
using FTM.Lib.Feeds;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using WireMock.Server;

namespace FTM.Lib.Tests.Feeds;

public class FeedHttpClientIntegrationTests : TestBase
{
    private WireMockServer _server = null!;
    private Uri _uri = null!;

    protected override async Task SetUp()
    {
        await base.SetUp();

        _server = WireMockServer.Start();
        SetupServer();
    }

    protected override async Task TearDown()
    {
        await base.TearDown();

        _server.Stop();
        _server.Dispose();
    }

    [Test]
    public async Task ReadString_Timeout_ShouldThrow_TimeoutException_As_InnerException()
    {
        using var client = _server.CreateClient();
        client.Timeout = TimeSpan.FromMilliseconds(200);

        try
        {
            _ = await FeedHttpClient.ReadString(_uri, client, null, CancellationToken.None);
            Assert.Fail();
        }
        catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
        {
            Assert.Pass();
        }
        catch
        {
            Assert.Fail();
        }
    }

    [Test]
    public async Task ReadString_Cancelled_ShouldThrow_TaskCanceledException_As_InnerException()
    {
        using var cts = new CancellationTokenSource(200);
        using var client = _server.CreateClient();

        try
        {
            _ = await FeedHttpClient.ReadString(_uri, client, null, cts.Token);
            Assert.Fail();
        }
        catch (TaskCanceledException ex) when (ex.InnerException is TaskCanceledException)
        {
            Assert.Pass();
        }
        catch
        {
            Assert.Fail();
        }
    }

    [Test]
    public async Task ReadString_Forbidden_ShouldThrow_HttpRequestException_WithResponseDetails()
    {
        _server
            .Given(Request.Create()
                .WithPath("/blocked.xml")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(403)
                .WithHeader("cf-mitigated", "challenge")
                .WithHeader("cf-ray", "a6ad7bbfbc0b4208-FRA")
                .WithBody("<html>\n<title>Just a moment...</title>\n</html>"));

        using var client = _server.CreateClient();
        var uri = new Uri($"{_server.Url}/blocked.xml");

        var ex = await Should.ThrowAsync<HttpRequestException>(() =>
            FeedHttpClient.ReadString(uri, client, "\"abc\"", CancellationToken.None));

        ex.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        ex.Message.ShouldContain("cf-mitigated: challenge");
        ex.Message.ShouldContain("cf-ray: a6ad7bbfbc0b4208-FRA");
        ex.Message.ShouldContain("sent ETag: \"abc\"");
        ex.Message.ShouldContain("body: <html> <title>Just a moment...</title> </html>");
    }

    [Test]
    public async Task ReadString_ErrorWithLongBody_ShouldTruncateBodyInMessage()
    {
        _server
            .Given(Request.Create()
                .WithPath("/error.xml")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(404)
                .WithBody(new string('x', 1000)));

        using var client = _server.CreateClient();
        var uri = new Uri($"{_server.Url}/error.xml");

        var ex = await Should.ThrowAsync<HttpRequestException>(() =>
            FeedHttpClient.ReadString(uri, client, null, CancellationToken.None));

        ex.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        ex.Message.ShouldEndWith("body: " + new string('x', 300));
    }

    private void SetupServer()
    {
        var delay = TimeSpan.FromSeconds(1);

        _server
            .Given(Request.Create()
                .WithPath("/feed.xml")
                .UsingGet())
            .RespondWith(Response.Create()
                .WithStatusCode(200)
                .WithBody("lorem ipsum")
                .WithDelay(delay));

        _uri = new Uri($"{_server.Url}/feed.xml");
    }
}