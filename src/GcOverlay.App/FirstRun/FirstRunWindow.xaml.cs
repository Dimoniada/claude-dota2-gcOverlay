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
        var text = new LocalizedText(l);
        Resources["L"] = text;
        InitializeComponent();
        _vm = vm;
        _l = l;
        DataContext = vm;
        void ApplyTitle() => Title = l.Get(StringKeys.FirstRunTitle);
        ApplyTitle();
        l.LanguageChanged += ApplyTitle;
        Closed += (_, _) =>
        {
            l.LanguageChanged -= ApplyTitle;
            text.Dispose();
        };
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
