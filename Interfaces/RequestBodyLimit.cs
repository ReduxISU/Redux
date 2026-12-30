using Microsoft.AspNetCore.Http.Features;

namespace API.Interfaces;

/// <summary>
/// Caps how many bytes a request body may hold (#523). Instances are parsed before any time or memory limit applies,
/// and reading a large one takes many times its size in memory, so a body past the cap is refused with HTTP 413 and
/// error "request_too_large" before it is read. A body that states its size (Content-Length) is refused at once; one
/// that doesn't (chunked) is refused when reading it passes the cap.
/// </summary>
public sealed class RequestBodyLimit {
    /// <summary>The setting that holds the cap in bytes. Zero or less turns the cap off.</summary>
    public const string MaxBytesKey = "ComputeLimits:MaxRequestBodyBytes";

    /// <summary>The cap when the setting is missing: 1 MiB, far more than any instance the frontends send.</summary>
    public const long DefaultMaxBytes = 1024 * 1024;

    /// <summary>The <c>error</c> of a request refused for its size.</summary>
    public const string RequestTooLargeError = "request_too_large";

    private readonly RequestDelegate _next;

    /// <summary>The cap in bytes, or null when it is off.</summary>
    public long? MaxBytes { get; }

    /// <summary>Reads the cap from <see cref="MaxBytesKey"/>, or uses <see cref="DefaultMaxBytes"/>.</summary>
    public RequestBodyLimit(RequestDelegate next, IConfiguration configuration) {
        _next = next;
        long max = configuration.GetValue<long?>(MaxBytesKey) ?? DefaultMaxBytes;
        MaxBytes = max > 0 ? max : null;
    }

    /// <summary>Refuses the request if its body is past the cap, or caps what the rest of the pipeline can read.</summary>
    public async Task InvokeAsync(HttpContext context) {
        if (MaxBytes is not { } max) {
            await _next(context);
            return;
        }
        // Kestrel enforces the same cap itself; the test server doesn't, which is what the wrapper below is for.
        if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } sizeFeature)
            sizeFeature.MaxRequestBodySize = max;

        if (context.Request.ContentLength > max) {
            await RefuseAsync(context, max);
            return;
        }
        context.Request.Body = new CappedStream(context.Request.Body, max);
        try {
            await _next(context);
        } catch (BadHttpRequestException ex) when (ex.StatusCode == StatusCodes.Status413PayloadTooLarge && !context.Response.HasStarted) {
            await RefuseAsync(context, max);
        }
    }

    private static Task RefuseAsync(HttpContext context, long max) {
        context.Response.StatusCode = StatusCodes.Status413PayloadTooLarge;
        return context.Response.WriteAsJsonAsync(Body(max));
    }

    /// <summary>The body of a request refused for its size, in the error contract of #933.</summary>
    public static object Body(long max) => new Dictionary<string, object?> {
        ["error"] = RequestTooLargeError,
        ["message"] = "The request is too large, so it wasn't read.",
        ["detail"] = $"A request body may hold at most {max:N0} bytes.",
        ["maxBytes"] = max,
        ["hint"] = "Send a smaller instance.",
    };

    // Counts what is read through it and throws the same exception Kestrel throws once the count passes the cap.
    private sealed class CappedStream(Stream inner, long max) : Stream {
        private long _read;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => _read; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => Count(inner.Read(buffer, offset, count));

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            Count(await inner.ReadAsync(buffer, cancellationToken));

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        private int Count(int n) {
            _read += n;
            if (_read > max)
                throw new BadHttpRequestException("The request body is too large.", StatusCodes.Status413PayloadTooLarge);
            return n;
        }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}
