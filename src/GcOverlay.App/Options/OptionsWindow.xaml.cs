using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using GcOverlay.App.Overlay;
using GcOverlay.App.Win32;
using GcOverlay.Core.Localization;
using GcOverlay.Core.Settings;
using GcOverlay.Presentation;
using GcOverlay.Presentation.Options;

namespace GcOverlay.App.Options;

/// <summary>
/// The options window (design goal 4). The view-model holds every rule; this class only feeds it keyboard input, key
/// boxes and focus changes, and lines the drop-down lists up with their selected text. Closing it any way other than
/// Save is Cancel.
/// </summary>
public partial class OptionsWindow : Window
{
    private const int VkEscape = 0x1B;
    private readonly OptionsViewModel _vm;
    private bool _closedByViewModel;

    public OptionsWindow(OptionsViewModel vm, ILocalizer l)
    {
        var text = new LocalizedText(l);
        Resources["L"] = text;
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        void ApplyTitle() => Title = l.Get(StringKeys.OptionsTitle);
        ApplyTitle();
        l.LanguageChanged += ApplyTitle;
        Closed += (_, _) =>
        {
            l.LanguageChanged -= ApplyTitle;
            text.Dispose();
        };
        vm.RequestClose += () =>
        {
            _closedByViewModel = true;
            Close();
        };

        // Save keeps where this window is (screen pixels), so it opens there next time.
        LocationChanged += (_, _) => ReportSpot();
        ContentRendered += (_, _) => ReportSpot();

        Header.MouseLeftButtonDown += (_, e) =>
        {
            if (e.OriginalSource is not Button)
            {
                DragMove();
            }
        };

        SetUpKeyBox(SteamKeyBox, () => vm.SteamKeyText, v => vm.SteamKeyText = v);
        SetUpKeyBox(StratzTokenBox, () => vm.StratzTokenText, v => vm.StratzTokenText = v);
        SetUpKeyBox(OpenDotaKeyBox, () => vm.OpenDotaKeyText, v => vm.OpenDotaKeyText = v);

        GamesBox.LostKeyboardFocus += (_, _) => vm.CommitGamesCommand.Execute(null);
        GamesBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                vm.CommitGamesCommand.Execute(null);
            }
        };

        LanguageBox.DropDownOpened += (_, _) => AlignListWithSelection(LanguageBox);
        SiteBox.DropDownOpened += (_, _) => AlignListWithSelection(SiteBox);
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (_vm.CapturingShowHotkey || _vm.CapturingDetailsKey)
        {
            e.Handled = true;
            if (key == Key.Escape)
            {
                _vm.OnKeyCaptured(new KeyCombo(false, false, false, VkEscape));
            }
            else if (_vm.CapturingDetailsKey)
            {
                _vm.OnKeyCaptured(new KeyCombo(false, false, false, VirtualKey(key)));
            }
            else if (!IsModifier(key))
            {
                var mods = Keyboard.Modifiers;
                _vm.OnKeyCaptured(new KeyCombo(mods.HasFlag(ModifierKeys.Control), mods.HasFlag(ModifierKeys.Shift), mods.HasFlag(ModifierKeys.Alt), VirtualKey(key)));
            }

            return;
        }

        if (key == Key.Escape)
        {
            e.Handled = true;
            Close();
            return;
        }

        // The show hotkey toggles the overlay (read globally by the overlay); here it must not also move focus.
        var held = Keyboard.Modifiers;
        if (!IsModifier(key) && _vm.IsShowHotkey(new KeyCombo(held.HasFlag(ModifierKeys.Control), held.HasFlag(ModifierKeys.Shift), held.HasFlag(ModifierKeys.Alt), VirtualKey(key))))
        {
            e.Handled = true;
            return;
        }

        base.OnPreviewKeyDown(e);
    }

    private void ReportSpot()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero && NativeMethods.GetWindowRect(hwnd, out var rect))
        {
            _vm.OnWindowMoved(rect.Left, rect.Top);
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_closedByViewModel)
        {
            _closedByViewModel = true;
            _vm.CancelCommand.Execute(null);
        }

        base.OnClosing(e);
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    /// <summary>Key boxes show the saved key; typing updates the view-model; leaving the box or Enter applies it.</summary>
    private void SetUpKeyBox(PasswordBox box, Func<string> read, Action<string> write)
    {
        box.Password = read();
        box.PasswordChanged += (_, _) => write(box.Password);
        box.LostKeyboardFocus += (_, _) => _vm.CommitKeysCommand.Execute(null);
        box.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                _vm.CommitKeysCommand.Execute(null);
            }
        };
    }

    /// <summary>Debug checks only: opens the language list and returns what it shows, to render it.</summary>
    public FrameworkElement? OpenLanguageListForRendering()
    {
        LanguageBox.IsDropDownOpen = true;
        return (LanguageBox.Template.FindName("PART_Popup", LanguageBox) as System.Windows.Controls.Primitives.Popup)?.Child as FrameworkElement;
    }

    /// <summary>
    /// The open list's items all start exactly where the closed box's text starts (design goal 4), whether that text is
    /// centered or, like the language box's, left-aligned.
    /// Measured from the template's "Selected" presenter once the list's items exist.
    /// </summary>
    private static void AlignListWithSelection(ComboBox box) =>
        box.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            if (box.Template.FindName("Selected", box) is not FrameworkElement selected)
            {
                return;
            }

            var left = Math.Max(0, selected.TranslatePoint(new Point(0, 0), box).X - 1);
            for (var i = 0; i < box.Items.Count; i++)
            {
                if (box.ItemContainerGenerator.ContainerFromIndex(i) is ComboBoxItem item)
                {
                    item.Padding = new Thickness(left, 0, 0, 0);
                }
            }
        });

    private static bool IsModifier(Key key) =>
        key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin;

    /// <summary>The Windows virtual-key code; left and right modifiers both map to the generic one GetAsyncKeyState reads.</summary>
    private static int VirtualKey(Key key) => key switch
    {
        Key.LeftCtrl or Key.RightCtrl => 0x11,
        Key.LeftShift or Key.RightShift => 0x10,
        Key.LeftAlt or Key.RightAlt => 0x12,
        _ => KeyInterop.VirtualKeyFromKey(key),
    };
}
