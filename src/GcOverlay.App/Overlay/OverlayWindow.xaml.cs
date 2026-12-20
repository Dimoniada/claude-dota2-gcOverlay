using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.Input;
using GcOverlay.App.Win32;
using GcOverlay.Core.Localization;
using GcOverlay.Core.Settings;
using GcOverlay.Presentation.Input;
using GcOverlay.Presentation.Overlay;

namespace GcOverlay.App.Overlay;

/// <summary>
/// The overlay window (design 6.4): borderless, transparent, always on top, never takes focus, and click-through except
/// while <see cref="OverlayViewModel.Clickable"/>. Keys are polled about 30 times a second with GetAsyncKeyState, so
/// Dota and Steam still get every key. It renders <see cref="OverlayViewModel"/> and feeds input back to it.
/// </summary>
public partial class OverlayWindow : Window
{
    private readonly OverlayViewModel _vm;
    private readonly ISettingsService _settings;
    private readonly HotkeyWatcher _keys;
    private readonly DispatcherTimer _poll;
    private IntPtr _hwnd;

    public OverlayWindow(OverlayViewModel vm, ISettingsService settings, ILocalizer l)
    {
        Resources["L"] = new LocalizedText(l);
        Resources["Open"] = new RelayCommand<string>(url =>
        {
            if (url is not null)
            {
                OpenUrl?.Invoke(url);
            }
        });
        InitializeComponent();
        _vm = vm;
        _settings = settings;
        DataContext = vm;

        _keys = new HotkeyWatcher(new AsyncKeyStateReader(), () => DebugSwitches.Sample || DotaWindow.IsForeground());
        _keys.ShowPressed += vm.OnShowHotkey;
        _keys.EscPressed += vm.OnEsc;

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            WindowStyles.MakeOverlay(_hwnd);
            WindowStyles.SetClickThrough(_hwnd, true);
        };
        new WindowInteropHelper(this).EnsureHandle();

        vm.PropertyChanged += OnViewModelChanged;
        Panel.MouseLeftButtonDown += OnPanelDrag;

        _poll = new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Input, (_, _) => Poll(), Dispatcher);
        _poll.Start();
    }

    public event Action<string>? OpenUrl;

    protected override void OnClosed(EventArgs e)
    {
        _poll.Stop();
        DetailsPopup.IsOpen = false;
        base.OnClosed(e);
    }

    private void Poll()
    {
        var current = _settings.Current;
        _keys.ShowHotkey = current.ShowHotkey;
        _keys.DetailsKey = current.DetailsKey;
        _keys.Tick();

        if (!IsVisible || _hwnd == IntPtr.Zero)
        {
            _vm.OnDetails(_keys.DetailsHeld, null, cursorOverOverlay: false);
            return;
        }

        if (DebugSwitches.SampleDetailsRow is { } index && _vm.LeftRows.Concat(_vm.RightRows).ElementAtOrDefault(index) is { } shown)
        {
            _vm.OnDetails(true, shown, cursorOverOverlay: true);
            return;
        }

        NativeMethods.GetCursorPos(out var cursor);
        NativeMethods.GetWindowRect(_hwnd, out var rect);
        var over = cursor.X >= rect.Left && cursor.X < rect.Right && cursor.Y >= rect.Top && cursor.Y < rect.Bottom;
        _vm.OnDetails(_keys.DetailsHeld, over ? RowAt(cursor) : null, over);
    }

    /// <summary>The player row under a screen point (physical pixels), found by hit-testing the window's visuals.</summary>
    private PlayerRowViewModel? RowAt(NativeMethods.Point cursor)
    {
        var point = PointFromScreen(new Point(cursor.X, cursor.Y));
        var hit = VisualTreeHelper.HitTest(this, point)?.VisualHit;
        for (var node = hit; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (node is FrameworkElement { Tag: "Row", DataContext: PlayerRowViewModel row })
            {
                return row;
            }
        }

        return null;
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(OverlayViewModel.Visible) when _vm.Visible:
                Show();
                Place();
                break;
            case nameof(OverlayViewModel.Visible):
                DetailsPopup.IsOpen = false;
                Hide();
                break;
            case nameof(OverlayViewModel.Clickable) when _hwnd != IntPtr.Zero:
                WindowStyles.SetClickThrough(_hwnd, !_vm.Clickable);
                break;
            case nameof(OverlayViewModel.Scale) when IsVisible:
                Place();
                break;
            case nameof(OverlayViewModel.DetailsRow):
                ShowDetails(_vm.DetailsRow);
                break;
        }
    }

    private void ShowDetails(PlayerRowViewModel? row)
    {
        var container = row is null ? null : ContainerOf(row);
        if (row is null || container is null)
        {
            DetailsPopup.IsOpen = false;
            return;
        }

        DetailsScale.ScaleX = DetailsScale.ScaleY = _vm.Scale;
        DetailsContent.Content = row;
        DetailsPopup.PlacementTarget = container;
        DetailsPopup.IsOpen = true;
    }

    private FrameworkElement? ContainerOf(PlayerRowViewModel row) =>
        (LeftList.ItemContainerGenerator.ContainerFromItem(row) ?? RightList.ItemContainerGenerator.ContainerFromItem(row)) as FrameworkElement;

    /// <summary>
    /// On Dota's monitor: the saved spot if the user dragged the overlay, otherwise centered at 13% from the top and
    /// 37% of the width (times the size option). Works in physical pixels, then converts the width for WPF.
    /// </summary>
    private void Place()
    {
        if (_hwnd == IntPtr.Zero)
        {
            return;
        }

        var (workArea, monitorScale) = DotaWindow.Monitor();
        var target = OverlayPlacement.Default(workArea, _vm.Scale);
        Width = target.Width / monitorScale;
        UpdateLayout();

        var current = _settings.Current;
        if (current is { OverlayLeft: { } left, OverlayTop: { } top })
        {
            target = OverlayPlacement.FromSaved(workArea, left, top, new ScreenSize(target.Width, ActualHeight * monitorScale));
        }

        NativeMethods.SetWindowPos(_hwnd, NativeMethods.HwndTopmost, (int)target.X, (int)target.Y, 0, 0,
            NativeMethods.SwpNoSize | NativeMethods.SwpNoActivate);
    }

    /// <summary>
    /// Dragging the panel anywhere except on a button, icon or link moves the overlay. It catches the mouse only while
    /// opened with the show hotkey or while the details key is held over it; otherwise clicks go to the game.
    /// </summary>
    private void OnPanelDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not Visual source || FindParent<System.Windows.Controls.Primitives.ButtonBase>(source) is not null)
        {
            return;
        }

        DragMove();
        var (workArea, _) = DotaWindow.Monitor();
        NativeMethods.GetWindowRect(_hwnd, out var rect);
        var (left, top) = OverlayPlacement.ToSaved(workArea, new ScreenPoint(rect.Left, rect.Top));
        _settings.Apply(_settings.Current with { OverlayLeft = left, OverlayTop = top });
        _settings.Save();
    }

    private static T? FindParent<T>(DependencyObject node)
        where T : DependencyObject
    {
        for (var current = node; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is T match)
            {
                return match;
            }
        }

        return null;
    }
}

/// <summary>Switches for trying the app on the desktop. Only Debug builds read them.</summary>
public static class DebugSwitches
{
#if DEBUG
    /// <summary>GCO_SAMPLE=1: show sample players and accept the show hotkey without Dota in front.</summary>
    public static bool Sample { get; } = Environment.GetEnvironmentVariable("GCO_SAMPLE") == "1";

    /// <summary>GCO_SAMPLE_DETAILS=n: keep the details list of row n open, as if the details key were held over it.</summary>
    public static int? SampleDetailsRow { get; } =
        int.TryParse(Environment.GetEnvironmentVariable("GCO_SAMPLE_DETAILS"), out var n) ? n : null;
#else
    public static bool Sample => false;

    public static int? SampleDetailsRow => null;
#endif
}
