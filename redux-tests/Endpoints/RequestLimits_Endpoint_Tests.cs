using System.Net;
using System.Text;
using System.Text.Json;
using API.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace redux_tests;
#pragma warning disable CS1591

// A host whose request body cap is small, so the tests don't have to send megabytes.
public class SmallBodyLimitAppFactory : AppFactory {
    public const long MaxBytes = 1000;

    protected override void ConfigureWebHost(IWebHostBuilder builder) {
        base.ConfigureWebHost(builder);
        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { [RequestBodyLimit.MaxBytesKey] = MaxBytes.ToString() }));
    }
}

// The request body cap and the CORS policy (#523).
public class RequestLimits_Endpoint_Tests : IClassFixture<SmallBodyLimitAppFactory>, IClassFixture<AppFactory> {
    private readonly HttpClient _small;
    private readonly HttpClient _default;

    public RequestLimits_Endpoint_Tests(SmallBodyLimitAppFactory small, AppFactory defaults) {
        _small = small.CreateClient();
        _default = defaults.CreateClient();
    }

    private const string SolvePath = "/ProblemProvider/solve?solver=CliqueBruteForce";

    private static string Body(int length) => JsonSerializer.Serialize(new string('x', length));

    // Content with no stated length, so the server only learns the size by reading it (as with chunked encoding).
    private sealed class NoLengthContent(string text) : HttpContent {
        private readonly byte[] _bytes = Encoding.UTF8.GetBytes(text);

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => stream.WriteAsync(_bytes).AsTask();

        protected override bool TryComputeLength(out long length) {
            length = 0;
            return false;
        }
    }

    private static async Task AssertTooLarge(HttpResponseMessage response, long max) {
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;
        Assert.Equal(RequestBodyLimit.RequestTooLargeError, body.GetProperty("error").GetString());
        Assert.Equal(max, body.GetProperty("maxBytes").GetInt64());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("message").GetString()));
        Assert.False(string.IsNullOrEmpty(body.GetProperty("hint").GetString()));
    }

    [Fact]
    public async Task ABodyPastTheCap_WithItsSizeStated_Answers413() {
        var response = await _small.PostAsync(SolvePath, new StringContent(Body(2000), Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);
        await AssertTooLarge(response, SmallBodyLimitAppFactory.MaxBytes);
    }

    // A body with no stated length (chunked) is only known to be too large once reading it passes the cap. The test
    // server states a length for every body it is given, so this runs the middleware on its own.
    [Theory]
    [InlineData(2000, true)]
    [InlineData(1000, false)]
    public async Task ABodyWithNoSizeStated_IsRefusedOnceReadingPassesTheCap(int length, bool refused) {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> {
            [RequestBodyLimit.MaxBytesKey] = SmallBodyLimitAppFactory.MaxBytes.ToString()
        }).Build();
        int readBytes = -1;
        var limit = new RequestBodyLimit(async ctx => {
            using var reader = new StreamReader(ctx.Request.Body);
            readBytes = (await reader.ReadToEndAsync()).Length;
            ctx.Response.StatusCode = 200;
        }, config);
        var context = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        context.Request.Body = new MemoryStream(new byte[length]);
        context.Response.Body = new MemoryStream();
        Assert.Null(context.Request.ContentLength);

        await limit.InvokeAsync(context);

        if (refused) {
            Assert.Equal(413, context.Response.StatusCode);
            context.Response.Body.Position = 0;
            var body = JsonDocument.Parse(context.Response.Body).RootElement;
            Assert.Equal(RequestBodyLimit.RequestTooLargeError, body.GetProperty("error").GetString());
        } else {
            Assert.Equal(200, context.Response.StatusCode);
            Assert.Equal(length, readBytes);
        }
    }

    [Fact]
    public async Task ABodyUnderTheCap_IsAnswered() {
        string instance = JsonSerializer.Serialize("{{1,2,3},{{1,2},{2,3}},2}");
        var response = await _small.PostAsync(SolvePath, new NoLengthContent(instance) { Headers = { ContentType = new("application/json") } },
            TestContext.Current.CancellationToken);
        Assert.NotEqual(HttpStatusCode.RequestEntityTooLarge, response.StatusCode);
    }

    [Fact]
    public async Task TheDefaultCap_IsOneMebibyte() {
        var response = await _default.PostAsync(SolvePath, new StringContent(Body(1024 * 1024 + 10), Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);
        await AssertTooLarge(response, RequestBodyLimit.DefaultMaxBytes);
    }

    [Fact]
    public async Task AnyOriginMayCall_WithoutCredentials() {
        var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("Origin", "https://example.org");
        var response = await _default.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.Equal("*", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
    }

    [Fact]
    public async Task APreflight_AllowsAPost() {
        var request = new HttpRequestMessage(HttpMethod.Options, SolvePath);
        request.Headers.Add("Origin", "https://example.org");
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type");
        var response = await _default.SendAsync(request, TestContext.Current.CancellationToken);
        Assert.True(response.IsSuccessStatusCode, response.StatusCode.ToString());
        Assert.Equal("*", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.False(response.Headers.Contains("Access-Control-Allow-Credentials"));
    }
}
