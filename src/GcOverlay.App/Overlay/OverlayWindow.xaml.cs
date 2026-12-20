using System.ComponentModel;
using System.Windows;
using GcOverlay.Core.Localization;
using GcOverlay.Core.Settings;
using GcOverlay.Presentation.Overlay;

namespace GcOverlay.App.Overlay;

/// <summary>The click-through overlay window. Shows and hides with <see cref="OverlayViewModel.Visible"/>.</summary>
public partial class OverlayWindow : Window
{
    private readonly OverlayViewModel _vm;

    public OverlayWindow(OverlayViewModel vm, ISettingsService settings, ILocalizer l)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        vm.PropertyChanged += OnViewModelChanged;
    }

    public event Action<string>? OpenUrl;

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OverlayViewModel.Visible))
        {
            if (_vm.Visible)
            {
                Show();
            }
            else
            {
                Hide();
            }
        }
    }

    internal void RaiseOpenUrl(string url) => OpenUrl?.Invoke(url);
}
