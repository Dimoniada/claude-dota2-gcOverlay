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

public partial class OverlayWindow : Window
{
    private readonly OverlayViewModel _vm;
    private readonly ISettingsService _settings;
    private readonly HotkeyWatcher _keys;
    private readonly DispatcherTimer _poll;
    private const int LeftButton = 0x01;
    private const int RightButton = 0x02;
    private bool _leftWasDown;

    public Func<bool> RecordingKey { get; set; } = () => false;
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

        _keys = new HotkeyWatcher(new AsyncKeyStateReader(), () => DebugSwitches.Sample
            || HotkeyGate.Allows(DotaWindow.IsForeground(), DotaWindow.OwnWindowIsForeground(), RecordingKey()));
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
        settings.Changed += OnSettingsChanged;
        Panel.MouseLeftButtonDown += OnPanelDrag;

        DetailsPopup.Opened += (_, _) =>
        {
            if (DetailsHandle() is var popup && popup != IntPtr.Zero)
            {
                WindowStyles.MakeNoActivate(popup);
                RaiseDetails();
            }
        };
        PreviewMouseDown += (_, _) =>
        {
            if (DetailsPopup.IsOpen)
            {
                Dispatcher.BeginInvoke(RaiseDetails, DispatcherPriority.Input);
            }
        };

        _poll = new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Input, (_, _) => Poll(), Dispatcher);
        _poll.Start();
    }

    public event Action<string>? OpenUrl;

    public bool PlaceAsGroupWith(Window other)
    {
        var otherHwnd = new WindowInteropHelper(other).Handle;
        if (_hwnd == IntPtr.Zero || otherHwnd == IntPtr.Zero || !IsVisible)
        {
            return false;
        }

        var (workArea, _) = DotaWindow.Monitor();
        NativeMethods.GetWindowRect(_hwnd, out var me);
        NativeMethods.GetWindowRect(otherHwnd, out var them);
        if (OverlayPlacement.CenteredStack(
                workArea,
                new ScreenSize(me.Right - me.Left, me.Bottom - me.Top),
                new ScreenSize(them.Right - them.Left, them.Bottom - them.Top),
                gap: 16) is not { } group)
        {
            return false;
        }

        var (top, bottom) = group;

        NativeMethods.SetWindowPos(_hwnd, NativeMethods.HwndTopmost, (int)top.X, (int)top.Y, 0, 0, NativeMethods.SwpNoSize | NativeMethods.SwpNoActivate);
        RaiseDetails();
        RaiseDetails();
        NativeMethods.SetWindowPos(otherHwnd, IntPtr.Zero, (int)bottom.X, (int)bottom.Y, 0, 0, NativeMethods.SwpNoSize | NativeMethods.SwpNoZOrder);
        var (left, topShare) = OverlayPlacement.ToSaved(workArea, new ScreenPoint((int)top.X, (int)top.Y));
        _vm.OnDragged(left, topShare);
        return true;
    }

    public void PlaceBeside(Window other)
    {
        var otherHwnd = new WindowInteropHelper(other).Handle;
        if (_hwnd == IntPtr.Zero || otherHwnd == IntPtr.Zero || !IsVisible)
        {
            return;
        }

        var (workArea, _) = DotaWindow.Monitor();
        NativeMethods.GetWindowRect(_hwnd, out var me);
        NativeMethods.GetWindowRect(otherHwnd, out var them);
        var spot = OverlayPlacement.Beside(
            new ScreenRect(me.Left, me.Top, me.Right - me.Left, me.Bottom - me.Top),
            new ScreenSize(them.Right - them.Left, them.Bottom - them.Top),
            workArea,
            gap: 16);
        NativeMethods.SetWindowPos(otherHwnd, IntPtr.Zero, (int)spot.X, (int)spot.Y, 0, 0, NativeMethods.SwpNoSize | NativeMethods.SwpNoZOrder);
    }

    protected override void OnClosed(EventArgs e)
    {
        _settings.Changed -= OnSettingsChanged;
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
        var over = Contains(rect, cursor);
        _vm.OnDetails(_keys.DetailsHeld, over ? RowAt(cursor) : null, over);
        WatchClicksElsewhere(cursor, over);
    }

    private void WatchClicksElsewhere(NativeMethods.Point cursor, bool overOverlay)
    {
        var mainButton = NativeMethods.GetSystemMetrics(NativeMethods.SmSwapButton) != 0 ? RightButton : LeftButton;
        var down = (NativeMethods.GetAsyncKeyState(mainButton) & 0x8000) != 0;
        var pressed = down && !_leftWasDown;
        _leftWasDown = down;
        if (!pressed || !_vm.HasClickedList)
        {
            return;
        }

        var overList = DetailsHandle() is var popup && popup != IntPtr.Zero && NativeMethods.GetWindowRect(popup, out var listRect) && Contains(listRect, cursor);
        if (!overList && !(overOverlay && _vm.Clickable))
        {
            _vm.OnClickedOutside();
        }
    }

    private static bool Contains(NativeMethods.Rect rect, NativeMethods.Point point) =>
        point.X >= rect.Left && point.X < rect.Right && point.Y >= rect.Top && point.Y < rect.Bottom;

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

    public FrameworkElement? OpenDetails => DetailsPopup.IsOpen ? DetailsContent : null;

    private IntPtr DetailsHandle() => (PresentationSource.FromVisual(DetailsContent) as HwndSource)?.Handle ?? IntPtr.Zero;

    private void RaiseDetails()
    {
        if (DetailsPopup.IsOpen && DetailsHandle() is var popup && popup != IntPtr.Zero)
        {
            NativeMethods.SetWindowPos(popup, NativeMethods.HwndTopmost, 0, 0, 0, 0,
                NativeMethods.SwpNoSize | NativeMethods.SwpNoMove | NativeMethods.SwpNoActivate);
        }
    }

    private FrameworkElement? ContainerOf(PlayerRowViewModel row) =>
        (LeftList.ItemContainerGenerator.ContainerFromItem(row) ?? RightList.ItemContainerGenerator.ContainerFromItem(row)) as FrameworkElement;

    private void OnSettingsChanged(AppSettings old, AppSettings next)
    {
        if (old.OverlayLeft != next.OverlayLeft || old.OverlayTop != next.OverlayTop)
        {
            Dispatcher.BeginInvoke(Place);
        }
    }

    private void Place()
    {
        if (_hwnd == IntPtr.Zero)
        {
            return;
        }

        var (workArea, monitorScale) = DotaWindow.Monitor();
        var target = OverlayPlacement.Default(workArea, OverlayPlacement.BaseWidth * _vm.Scale * monitorScale);
        Width = target.Width / monitorScale;
        UpdateLayout();

        var current = _settings.Current;
        if (current is { OverlayLeft: { } left, OverlayTop: { } top })
        {
            target = OverlayPlacement.FromSaved(workArea, left, top, new ScreenSize(target.Width, ActualHeight * monitorScale));
        }

        NativeMethods.SetWindowPos(_hwnd, NativeMethods.HwndTopmost, (int)target.X, (int)target.Y, 0, 0,
            NativeMethods.SwpNoSize | NativeMethods.SwpNoActivate);
        RaiseDetails();
    }

    private void OnPanelDrag(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is not Visual source || FindParent<System.Windows.Controls.Primitives.ButtonBase>(source) is not null)
        {
            return;
        }

        var clicked = FindParent<FrameworkElement>(source, element => element is { Tag: "Row", DataContext: PlayerRowViewModel })?.DataContext as PlayerRowViewModel;

        if (DetailsPopup.IsOpen || e.LeftButton != MouseButtonState.Pressed || Mouse.LeftButton != MouseButtonState.Pressed)
        {
            _vm.OnRowClicked(clicked);
            return;
        }

        NativeMethods.GetWindowRect(_hwnd, out var before);
        DragMove();
        NativeMethods.GetWindowRect(_hwnd, out var after);
        if (before.Left == after.Left && before.Top == after.Top)
        {
            _vm.OnRowClicked(clicked);
            return;
        }

        var (workArea, _) = DotaWindow.Monitor();
        var (left, top) = OverlayPlacement.ToSaved(workArea, new ScreenPoint(after.Left, after.Top));
        _vm.OnDragged(left, top);
    }

    private static T? FindParent<T>(DependencyObject node, Func<T, bool>? match = null)
        where T : DependencyObject
    {
        for (var current = node; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (current is T found && (match is null || match(found)))
            {
                return found;
            }
        }

        return null;
    }
}

public static class DebugSwitches
{
#if DEBUG
    public static bool Sample { get; } = Environment.GetEnvironmentVariable("GCO_SAMPLE") == "1";

    public static int? SampleDetailsRow { get; } =
        int.TryParse(Environment.GetEnvironmentVariable("GCO_SAMPLE_DETAILS"), out var n) ? n : null;

    public static int? OptionsSection { get; } =
        int.TryParse(Environment.GetEnvironmentVariable("GCO_OPTIONS_SECTION"), out var s) ? s : null;

    public static string? RenderOptionsTo { get; } = Environment.GetEnvironmentVariable("GCO_RENDER_OPTIONS");

    public static string? RenderFirstRunTo { get; } = Environment.GetEnvironmentVariable("GCO_RENDER_FIRSTRUN");

    public static string? RenderOverlayTo { get; } = Environment.GetEnvironmentVariable("GCO_RENDER_OVERLAY");

    public static string? DataFolder { get; } = Environment.GetEnvironmentVariable("GCO_DATA_DIR") is { Length: > 0 } d ? d : null;

    public static bool SampleChecks { get; } = Environment.GetEnvironmentVariable("GCO_SAMPLE_CHECKS") == "1";

    public static string? RenderLanguageListTo { get; } = Environment.GetEnvironmentVariable("GCO_RENDER_LANGUAGE_LIST");

    public static string? Language { get; } = Environment.GetEnvironmentVariable("GCO_LANG") is { Length: > 0 } lang ? lang : null;

    public static string? UpdateUrl { get; } =
        Uri.TryCreate(Environment.GetEnvironmentVariable("GCO_UPDATE_URL"), UriKind.Absolute, out var update) && update.IsLoopback ? update.ToString() : null;
#else
    public static bool Sample => false;

    public static int? SampleDetailsRow => null;

    public static int? OptionsSection => null;

    public static string? RenderOptionsTo => null;

    public static string? RenderFirstRunTo => null;

    public static string? RenderOverlayTo => null;

    public static bool SampleChecks => false;

    public static string? DataFolder => null;

    public static string? Language => null;

    public static string? UpdateUrl => null;

    public static string? RenderLanguageListTo => null;
#endif

    public static void SaveRendering(FrameworkElement window, string path)
    {
        var dpi = VisualTreeHelper.GetDpi(window);
        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(
            (int)(window.ActualWidth * dpi.DpiScaleX), (int)(window.ActualHeight * dpi.DpiScaleY),
            96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY, PixelFormats.Pbgra32);
        bitmap.Render(window);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using var file = System.IO.File.Create(path);
        encoder.Save(file);
    }
}
