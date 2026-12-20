using System.Windows;
using GcOverlay.Core.Localization;
using GcOverlay.Presentation;
using Forms = System.Windows.Forms;

namespace GcOverlay.App;

/// <summary>The tray icon and its menu: Show or hide overlay, Options, Check for updates..., Quit (design 6.5; owner, 2026-12-20).</summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly ILocalizer _l;
    private readonly Forms.ToolStripItem _options;
    private readonly Forms.ToolStripItem _toggle;
    private readonly Forms.ToolStripItem _checkUpdates;
    private readonly Forms.ToolStripItem _quit;
    private string _appName;

    public TrayIcon(ILocalizer l, Action showOptions, Action toggleOverlay, Action checkUpdates, Action quit)
    {
        _l = l;
        _appName = l.Get(StringKeys.AppName);
        var menu = new Forms.ContextMenuStrip();
        _toggle = menu.Items.Add(l.Get(StringKeys.TrayToggle), null, (_, _) => toggleOverlay());
        _options = menu.Items.Add(l.Get(StringKeys.TrayOptions), null, (_, _) => showOptions());
        _checkUpdates = menu.Items.Add(l.Get(StringKeys.OptionsCheckUpdates), null, (_, _) => checkUpdates());
        menu.Items.Add(new Forms.ToolStripSeparator());
        _quit = menu.Items.Add(l.Get(StringKeys.TrayQuit), null, (_, _) => quit());
        DarkTrayMenuRenderer.Apply(menu);
        l.LanguageChanged += OnLanguageChanged;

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

    private void OnLanguageChanged()
    {
        _appName = _l.Get(StringKeys.AppName);
        _icon.Text = _appName;
        _options.Text = _l.Get(StringKeys.TrayOptions);
        _toggle.Text = _l.Get(StringKeys.TrayToggle);
        _checkUpdates.Text = _l.Get(StringKeys.OptionsCheckUpdates);
        _quit.Text = _l.Get(StringKeys.TrayQuit);
    }

    public void Dispose()
    {
        _l.LanguageChanged -= OnLanguageChanged;
        _icon.Visible = false;
        _icon.Dispose();
    }
}
