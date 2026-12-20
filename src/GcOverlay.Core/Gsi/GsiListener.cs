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

    /// <exception cref="GsiListenerException">The port is already taken.</exception>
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
                $"Port {config.Port} is already in use. Close the other program or choose another port.");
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
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(ConnectionTimeout);
                var stream = client.GetStream();
                body = await HttpRequestReader.ReadBodyAsync(stream, timeout.Token).ConfigureAwait(false);
                await stream.WriteAsync(OkResponse, timeout.Token).ConfigureAwait(false);
            }
            catch (Exception e) when (e is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
            {
                logger.LogDebug(e, "GSI connection dropped");
                return;
            }

            if (body is null)
            {
                WarnOnce(ref _warnedUnreadable,
                    "A GSI request could not be read (no Content-Length or chunked body). Payloads in this format are ignored.");
            }
            else if (HasValidToken(body))
            {
                Raise(body);
            }
            else
            {
                WarnOnce(ref _warnedWrongToken,
                    "GSI payloads are being ignored because their token doesn't match. Restart Dota 2 so it reads the current config.");
            }
        }
    }

    private void WarnOnce(ref int flag, string message)
    {
        if (Interlocked.Exchange(ref flag, 1) == 0)
        {
            logger.LogWarning("{Message}", message);
        }
    }

    private bool HasValidToken(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("auth", out var auth)
                && auth.ValueKind == JsonValueKind.Object
                && auth.TryGetProperty("token", out var token)
                && token.ValueKind == JsonValueKind.String
                && string.Equals(token.GetString(), config.Token, StringComparison.Ordinal);
        }
        catch (JsonException e)
        {
            logger.LogDebug(e, "GSI payload is not valid JSON");
            return false;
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
