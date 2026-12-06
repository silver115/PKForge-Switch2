using System.Net;

namespace PKForge.App.Services;

/// <summary>
/// HttpClient over the console's own HTTPS (mbedTLS in pkfhost), because .NET's TLS does not run on the console. GET
/// only; the answer keeps its status, so callers handle a 403 or 404 as they do elsewhere.
/// </summary>
public sealed class ConsoleHttps(Func<string, Stream> connect) : HttpMessageHandler
{
    private const int MaxBytes = 8 << 20;

    /// <summary>Set by the host at start; null when the console cannot connect.</summary>
    public static ConsoleHttps? Default { get; set; }

    // .NET's TLS does not run on the console, the host's HTTPS does. It cannot stop a request part-way,
    // so the timeout stays above its 15 s native reply wait: a request given up on would still hold its connection.
    /// <summary>The one client every console download uses; each request goes to whatever <see cref="Default"/> is when it is sent.</summary>
    public static HttpClient Client { get; } = new(new Forwarder()) { Timeout = TimeSpan.FromSeconds(45) };

    sealed class Forwarder : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var console = Default ?? throw new HttpRequestException("The console has no network connection.");
            return new HttpMessageInvoker(console, disposeHandler: false).SendAsync(request, cancellationToken);
        }
    }

    private readonly SemaphoreSlim _one = new(1);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // Wait without holding a thread: a request given up on while waiting never goes out.
        await _one.WaitAsync(cancellationToken).ConfigureAwait(false);
        // A started request cannot stop part-way, so it runs to the end and a cancel returns at once. No token here: a cancel before the task starts would skip the finally.
        var send = Task.Run(() =>
        {
            try
            {
                var uri = request.RequestUri!;
                var accept = request.Headers.Accept.Count > 0 ? request.Headers.Accept.ToString() : "*/*";
                var (status, body) = GiftUpdates.Send(connect, uri.Host, uri.PathAndQuery, MaxBytes, accept);
                return new HttpResponseMessage((HttpStatusCode)status) { Content = new ByteArrayContent(body), RequestMessage = request };
            }
            finally { _one.Release(); }
        });
        return await send.WaitAsync(cancellationToken).ConfigureAwait(false);
    }
}
