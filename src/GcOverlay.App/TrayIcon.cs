using System.Windows;
using GcOverlay.Core.Localization;
using GcOverlay.Presentation;
using Forms = System.Windows.Forms;

namespace GcOverlay.App;

/// <summary>The tray icon and its menu: Options, Show or hide overlay, Quit (design 6.5).</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly string _appName;

    public TrayIcon(ILocalizer l, Action showOptions, Action toggleOverlay, Action quit)
    {
        _appName = l.Get(StringKeys.AppName);
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(l.Get(StringKeys.TrayOptions), null, (_, _) => showOptions());
        menu.Items.Add(l.Get(StringKeys.TrayToggle), null, (_, _) => toggleOverlay());
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(l.Get(StringKeys.TrayQuit), null, (_, _) => quit());
        DarkTrayMenuRenderer.Apply(menu);

        using var stream = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico")).Stream;
        _icon = new Forms.NotifyIcon
        {
            Icon = new System.Drawing.Icon(stream),
            Text = _appName,
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.DoubleClick += (_, _) => showOptions();
    }

    public void ShowBalloon(string text) => _icon.ShowBalloonTip(5000, _appName, text, Forms.ToolTipIcon.Info);

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
