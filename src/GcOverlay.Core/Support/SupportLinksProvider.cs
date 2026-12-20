namespace GcOverlay.Core.Support;

public sealed record SupportLinks(string? IngUrl, string? WiseUrl, byte[]? IngQr);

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
