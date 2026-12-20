using System.Net;
using System.Text;

namespace GcOverlay.Core.Tests.TestDoubles;

public sealed class FakeHttpHandler : HttpMessageHandler
{
    private readonly Queue<(HttpStatusCode Status, string Body, Exception? Error)> _responses = new();

    public List<Uri> Requests { get; } = [];

    public FakeHttpHandler Respond(HttpStatusCode status, string body)
    {
        _responses.Enqueue((status, body, null));
        return this;
    }

    public FakeHttpHandler Throw(Exception error)
    {
        _responses.Enqueue((default, "", error));
        return this;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request.RequestUri!);
        var (status, body, error) = _responses.Count > 0 ? _responses.Dequeue() : (HttpStatusCode.NotFound, "", null);
        if (error is not null)
        {
            return Task.FromException<HttpResponseMessage>(error);
        }

        return Task.FromResult(new HttpResponseMessage(status)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        });
    }
}
