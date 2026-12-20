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

        Assert.Equal(HttpStatusCode.OK, status);
        Assert.False(raised);
    }

    [Fact]
    public async Task Junk_body_does_not_use_up_the_token_warning()
    {
        var port = FreePort();
        var logger = new TestDoubles.CapturingLogger<GsiListener>();
        await using var listener = new GsiListener(new GsiConfig(port, "t1"), logger);
        listener.Start();

        await Post(port, "not json at all");
        Assert.DoesNotContain(logger.Entries, e => e.Level == Microsoft.Extensions.Logging.LogLevel.Warning);

        await Post(port, "{\"auth\":{\"token\":\"old\"}}");
        var warning = Assert.Single(logger.Entries, e => e.Level == Microsoft.Extensions.Logging.LogLevel.Warning);
        Assert.Contains("Restart Dota 2", warning.Message);
    }

    [Fact]
    public async Task Warns_once_about_wrong_token()
    {
        var port = FreePort();
        var logger = new TestDoubles.CapturingLogger<GsiListener>();
        await using var listener = new GsiListener(new GsiConfig(port, "t1"), logger);
        listener.Start();

        await Post(port, "{\"auth\":{\"token\":\"old\"}}");
        await Post(port, "{\"auth\":{\"token\":\"old\"}}");

        var warning = Assert.Single(logger.Entries, e => e.Level == Microsoft.Extensions.Logging.LogLevel.Warning);
        Assert.Contains("Restart Dota 2", warning.Message);
    }

    [Fact]
    public async Task Warns_about_unreadable_request()
    {
        var port = FreePort();
        var logger = new TestDoubles.CapturingLogger<GsiListener>();
        await using var listener = new GsiListener(new GsiConfig(port, "t1"), logger);
        listener.Start();

        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, port, TestContext.Current.CancellationToken);
            var stream = client.GetStream();
            await stream.WriteAsync("POST / HTTP/1.1\r\nHost: x\r\n\r\n{}"u8.ToArray(), TestContext.Current.CancellationToken);
            var buffer = new byte[256];
            _ = await stream.ReadAsync(buffer, TestContext.Current.CancellationToken);
        }

        Assert.Contains(logger.Entries, e =>
            e.Level == Microsoft.Extensions.Logging.LogLevel.Warning && e.Message.Contains("could not be read"));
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
