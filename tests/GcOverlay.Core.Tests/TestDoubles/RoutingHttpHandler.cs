using System.Net;
using System.Text;

namespace GcOverlay.Core.Tests.TestDoubles;

/// <summary>Answers requests by URL rule (first match wins), for clients that send requests in parallel. Thread-safe.</summary>
public sealed class RoutingHttpHandler : HttpMessageHandler
{
    private readonly Lock _gate = new();
    private readonly List<(Func<Uri, bool> Match, Func<HttpRequestMessage, HttpResponseMessage> Respond)> _routes = [];
    private readonly List<HttpRequestMessage> _requests = [];

    public IReadOnlyList<HttpRequestMessage> Requests
    {
        get
        {
            lock (_gate)
            {
                return [.. _requests];
            }
        }
    }

    public IReadOnlyList<string> Urls => Requests.Select(r => r.RequestUri!.ToString()).ToList();

    /// <summary>Requests whose URL contains <paramref name="part"/>.</summary>
    public int Count(string part) => Urls.Count(u => u.Contains(part, StringComparison.Ordinal));

    public RoutingHttpHandler On(string urlPart, HttpStatusCode status, string body) =>
        On(u => u.ToString().Contains(urlPart, StringComparison.Ordinal), _ => Response(status, body));

    public RoutingHttpHandler On(Func<Uri, bool> match, Func<HttpRequestMessage, HttpResponseMessage> respond)
    {
        lock (_gate)
        {
            _routes.Add((match, respond));
        }

        return this;
    }

    /// <summary>Replaces all routes; requests already made stay recorded.</summary>
    public void ClearRoutes()
    {
        lock (_gate)
        {
            _routes.Clear();
        }
    }

    public static HttpResponseMessage Response(HttpStatusCode status, string body) =>
        new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Func<HttpRequestMessage, HttpResponseMessage>? respond;
        lock (_gate)
        {
            _requests.Add(request);
            respond = _routes.FirstOrDefault(r => r.Match(request.RequestUri!)).Respond;
        }

        return Task.FromResult(respond?.Invoke(request) ?? Response(HttpStatusCode.NotFound, ""));
    }
}
