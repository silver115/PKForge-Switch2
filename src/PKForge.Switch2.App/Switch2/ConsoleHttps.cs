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

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        // A request cannot stop part-way, so a cancel returns at once and the request ends on its own.
        Task.Run(() =>
        {
            var uri = request.RequestUri!;
            var accept = request.Headers.Accept.Count > 0 ? request.Headers.Accept.ToString() : "*/*";
            var (status, body) = GiftUpdates.Send(connect, uri.Host, uri.PathAndQuery, MaxBytes, accept);
            return new HttpResponseMessage((HttpStatusCode)status) { Content = new ByteArrayContent(body), RequestMessage = request };
        }, cancellationToken).WaitAsync(cancellationToken);
}
