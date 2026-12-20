using System.Windows;
using GcOverlay.App.Overlay;
using GcOverlay.Core.Localization;
using GcOverlay.Presentation;
using GcOverlay.Presentation.FirstRun;
using Microsoft.Win32;

namespace GcOverlay.App.FirstRun;

/// <summary>The first-run screen (design 6.5): Borderless Window, keys, and installing the game data feed.</summary>
public partial class FirstRunWindow : Window
{
    private readonly FirstRunViewModel _vm;
    private readonly ILocalizer _l;

    public FirstRunWindow(FirstRunViewModel vm, ILocalizer l)
    {
        Resources["L"] = new LocalizedText(l);
        InitializeComponent();
        _vm = vm;
        _l = l;
        DataContext = vm;
        Title = l.Get(StringKeys.FirstRunTitle);
        vm.RequestClose += Close;
        Header.MouseLeftButtonDown += (_, _) => DragMove();
    }

    private void OnChooseFolder(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = _l.Get(StringKeys.FirstRunChooseFolder) };
        if (dialog.ShowDialog(this) == true)
        {
            _vm.ChooseFolderCommand.Execute(dialog.FolderName);
        }
    }
}
