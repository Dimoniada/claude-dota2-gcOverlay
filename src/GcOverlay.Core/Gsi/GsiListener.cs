using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace GcOverlay.Core.Gsi;

/// <summary>
/// Receives Dota's Game State Integration POSTs on 127.0.0.1. Uses a plain TcpListener so no admin rights
/// or URL reservation are needed. Every connection gets "200 OK"; only payloads with the right token are raised.
/// </summary>
public sealed class GsiListener(GsiConfig config, ILogger<GsiListener> logger) : IAsyncDisposable
{
    private static readonly byte[] OkResponse =
        "HTTP/1.1 200 OK\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"u8.ToArray();
    private static readonly TimeSpan ConnectionTimeout = TimeSpan.FromSeconds(5);

    private TcpListener? _listener;
    private CancellationTokenSource? _stop;
    private Task? _acceptLoop;
    private int _warnedUnreadable;
    private int _warnedWrongToken;

    /// <summary>Raised with the raw JSON of each payload whose auth.token matches the config.</summary>
    public event Action<string>? PayloadReceived;

    /// <exception cref="GsiListenerException">The port is taken by another program or reserved by Windows (access denied).</exception>
    public void Start()
    {
        var listener = new TcpListener(IPAddress.Loopback, config.Port) { ExclusiveAddressUse = true };
        try
        {
            listener.Start();
        }
        catch (SocketException e) when (e.SocketErrorCode is SocketError.AddressAlreadyInUse or SocketError.AccessDenied)
        {
            throw new GsiListenerException(
                $"Port {config.Port} can't be used: another program has it, or Windows reserved it.");
        }

        _listener = listener;
        _stop = new CancellationTokenSource();
        _acceptLoop = AcceptLoopAsync(listener, _stop.Token);
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
            }
            catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException)
            {
                return;
            }
            catch (SocketException e)
            {
                logger.LogDebug(e, "GSI accept failed");
                continue;
            }

            _ = HandleConnectionAsync(client, ct);
        }
    }

    private async Task HandleConnectionAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        {
            string? body;
            bool accepted;
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(ConnectionTimeout);
                var stream = client.GetStream();
                body = await HttpRequestReader.ReadBodyAsync(stream, timeout.Token).ConfigureAwait(false);

                // Judge (and warn) before replying, so the sender's reply means "this request was handled".
                accepted = Accept(body);
                await stream.WriteAsync(OkResponse, timeout.Token).ConfigureAwait(false);
            }
            catch (Exception e) when (e is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
            {
                logger.LogDebug(e, "GSI connection dropped");
                return;
            }

            if (accepted)
            {
                Raise(body!);
            }
        }
    }

    /// <summary>True when the body is a GSI payload with our token. Warns once per kind of problem the user can act on.</summary>
    private bool Accept(string? body)
    {
        if (body is null)
        {
            WarnOnce(ref _warnedUnreadable,
                "A GSI request could not be read (no Content-Length or chunked body). Payloads in this format are ignored.");
            return false;
        }

        switch (ReadToken(body))
        {
            case { } token when string.Equals(token, config.Token, StringComparison.Ordinal):
                return true;
            case not null:
                WarnOnce(ref _warnedWrongToken,
                    "GSI payloads are being ignored because their token doesn't match. Restart Dota 2 so it reads the current config.");
                return false;
            default:
                logger.LogDebug("Ignored a request that isn't a GSI payload");
                return false;
        }
    }

    /// <summary>The value of auth.token, or null when the body isn't a JSON object carrying one.</summary>
    private string? ReadToken(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                   && doc.RootElement.TryGetProperty("auth", out var auth)
                   && auth.ValueKind == JsonValueKind.Object
                   && auth.TryGetProperty("token", out var token)
                   && token.ValueKind == JsonValueKind.String
                ? token.GetString()
                : null;
        }
        catch (JsonException e)
        {
            logger.LogDebug(e, "GSI request body is not valid JSON");
            return null;
        }
    }

    private void WarnOnce(ref int flag, string message)
    {
        if (Interlocked.Exchange(ref flag, 1) == 0)
        {
            logger.LogWarning("{Message}", message);
        }
    }

    private void Raise(string body)
    {
        try
        {
            PayloadReceived?.Invoke(body);
        }
        catch (Exception e)
        {
            logger.LogError(e, "GSI payload handler failed");
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_stop is null)
        {
            return;
        }

        await _stop.CancelAsync().ConfigureAwait(false);
        _listener?.Stop();
        if (_acceptLoop is not null)
        {
            await _acceptLoop.ConfigureAwait(false);
        }

        _stop.Dispose();
        _stop = null;
    }
}
