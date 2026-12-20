namespace GcOverlay.Core.Support;

/// <summary>The "Support the project" row. A null link hides its line; no ING link also hides the QR code.</summary>
public sealed record SupportLinks(string? IngUrl, string? WiseUrl, byte[]? IngQr);

/// <summary>
/// The support links and QR code ship with the app; at start the app tries the current copies on GitHub, kept in memory
/// only, so a changed link reaches users without a new release. Each file falls back to its bundled copy on any failure.
/// </summary>
public sealed class SupportLinksProvider(HttpClient http, string bundledFolder)
{
    public const string IngLinkFile = "support-link-ing.txt";
    public const string WiseLinkFile = "support-link-wise.txt";
    public const string IngQrFile = "support-qr-ing.jpg";
    private const string RawBase = "https://raw.githubusercontent.com/Dimoniada/claude-dota2-gcOverlay/main/assets/support/";

    public SupportLinks LoadBundled()
    {
        var ing = Link(ReadText(IngLinkFile));
        return new SupportLinks(ing, Link(ReadText(WiseLinkFile)), ing is null ? null : ReadBytes(IngQrFile));
    }

    public async Task<SupportLinks> RefreshAsync(SupportLinks bundled, CancellationToken ct)
    {
        var ingText = await FetchAsync(IngLinkFile, ct).ConfigureAwait(false);
        var wiseText = await FetchAsync(WiseLinkFile, ct).ConfigureAwait(false);
        var qr = await FetchAsync(IngQrFile, ct).ConfigureAwait(false);

        var wise = wiseText is null ? bundled.WiseUrl : Link(System.Text.Encoding.UTF8.GetString(wiseText));
        var remoteIng = ingText is null ? null : Link(System.Text.Encoding.UTF8.GetString(ingText));

        // An emptied remote ING link hides ING. A new one is used only together with the new QR: ING payment requests
        // can expire, so a new link with the old QR would send people to a dead request.
        if (ingText is not null && remoteIng is null)
        {
            return new SupportLinks(null, wise, null);
        }

        return remoteIng is not null && qr is not null
            ? new SupportLinks(remoteIng, wise, qr)
            : new SupportLinks(bundled.IngUrl, wise, bundled.IngUrl is null ? null : bundled.IngQr);
    }

    private static string? Link(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private string? ReadText(string name) =>
        File.Exists(Path.Combine(bundledFolder, name)) ? File.ReadAllText(Path.Combine(bundledFolder, name)) : null;

    private byte[]? ReadBytes(string name) =>
        File.Exists(Path.Combine(bundledFolder, name)) ? File.ReadAllBytes(Path.Combine(bundledFolder, name)) : null;

    /// <summary>The remote file's bytes, or null on any failure (so the bundled copy is used).</summary>
    private async Task<byte[]?> FetchAsync(string name, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, RawBase + name);
            request.Headers.TryAddWithoutValidation("User-Agent", AppInfo.UserAgent);
            using var response = await http.SendAsync(request, ct).ConfigureAwait(false);
            return response.IsSuccessStatusCode ? await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false) : null;
        }
        catch (HttpRequestException)
        {
            return null;
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return null;
        }
    }
}
