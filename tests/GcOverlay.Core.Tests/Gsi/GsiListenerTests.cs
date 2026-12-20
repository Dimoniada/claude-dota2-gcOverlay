using System.Net;
using System.Net.Sockets;
using System.Text;
using GcOverlay.Core.Gsi;
using Microsoft.Extensions.Logging.Abstractions;

namespace GcOverlay.Core.Tests.Gsi;

public class GsiListenerTests
{
    private static int FreePort()
    {
        var probe = new TcpListener(IPAddress.Loopback, 0);
        probe.Start();
        var port = ((IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        return port;
    }

    private static GsiListener NewListener(int port, string token) =>
        new(new GsiConfig(port, token), NullLogger<GsiListener>.Instance);

    private static async Task<HttpStatusCode> Post(int port, string json)
    {
        using var http = new HttpClient();
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await http.PostAsync($"http://127.0.0.1:{port}/", content, TestContext.Current.CancellationToken);
        return response.StatusCode;
    }

    [Fact]
    public async Task Raises_event_for_valid_token()
    {
        var port = FreePort();
        await using var listener = NewListener(port, "t1");
        var received = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        listener.PayloadReceived += json => received.TrySetResult(json);
        listener.Start();
        const string payload = "{\"auth\":{\"token\":\"t1\"},\"map\":{}}";

        var status = await Post(port, payload);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.Equal(payload, await received.Task.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Ignores_wrong_token()
    {
        var port = FreePort();
        await using var listener = NewListener(port, "t1");
        var raised = false;
        listener.PayloadReceived += _ => raised = true;
        listener.Start();

        var status = await Post(port, "{\"auth\":{\"token\":\"wrong\"},\"map\":{}}");
        await Task.Delay(500, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.False(raised);
    }

    [Fact]
    public async Task Start_throws_clear_error_when_port_in_use()
    {
        var port = FreePort();
        var holder = new TcpListener(IPAddress.Loopback, port);
        holder.Start();
        try
        {
            await using var listener = NewListener(port, "t1");

            var error = Assert.Throws<GsiListenerException>(listener.Start);

            Assert.Contains("already in use", error.Message);
        }
        finally
        {
            holder.Stop();
        }
    }
}
