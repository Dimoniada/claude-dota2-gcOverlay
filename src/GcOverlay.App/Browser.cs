using System.Diagnostics;

namespace GcOverlay.App;

/// <summary>Opens links in the default browser. Only https links are opened; the app builds all of them itself.</summary>
public static class Browser
{
    public static void Open(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps)
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
    }
}
