using System.Windows;
using GcOverlay.Core.Localization;
using GcOverlay.Presentation;
using GcOverlay.Presentation.FirstRun;

namespace GcOverlay.App.FirstRun;

/// <summary>The first-run screen.</summary>
public partial class FirstRunWindow : Window
{
    public FirstRunWindow(FirstRunViewModel vm, ILocalizer l)
    {
        InitializeComponent();
        DataContext = vm;
        Title = l.Get(StringKeys.FirstRunTitle);
        DoneButton.Content = l.Get(StringKeys.FirstRunDone);
        vm.RequestClose += Close;
    }
}
