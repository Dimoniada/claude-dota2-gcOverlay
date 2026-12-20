using System.ComponentModel;
using System.Windows;
using GcOverlay.Core.Localization;
using GcOverlay.Presentation;
using GcOverlay.Presentation.Options;

namespace GcOverlay.App.Options;

/// <summary>The options window. Closing it any other way than Save is Cancel.</summary>
public partial class OptionsWindow : Window
{
    private readonly OptionsViewModel _vm;
    private bool _closedByViewModel;

    public OptionsWindow(OptionsViewModel vm, ILocalizer l)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Title = l.Get(StringKeys.OptionsTitle);
        CancelButton.Content = l.Get(StringKeys.OptionsCancel);
        SaveButton.Content = l.Get(StringKeys.OptionsSave);
        vm.RequestClose += () =>
        {
            _closedByViewModel = true;
            Close();
        };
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
}
