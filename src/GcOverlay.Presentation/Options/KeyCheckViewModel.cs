using CommunityToolkit.Mvvm.ComponentModel;
using GcOverlay.Core.Keys;
using GcOverlay.Core.Localization;

namespace GcOverlay.Presentation.Options;

/// <summary>How a check result is colored: green, red, amber, or gray.</summary>
public enum KeyCheckState
{
    None,
    Checking,
    Good,
    Bad,
    Warning,
    Muted,
}

/// <summary>
/// The result of one Check button, shown after the link under the key's label (owner, 2026-12-20). It names the service
/// and says "key" or "token" as the service does.
/// </summary>
public sealed partial class KeyCheckViewModel(string serviceName, bool isToken, ILocalizer l) : ObservableObject
{
    private KeyCheckResult? _shown;

    [ObservableProperty]
    public partial string Text { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial KeyCheckState State { get; private set; }

    public void Start()
    {
        _shown = null;
        Text = l.Get(StringKeys.CheckChecking);
        State = KeyCheckState.Checking;
    }

    /// <summary>Shows the current result again, in the language now in use.</summary>
    public void RefreshText()
    {
        if (_shown is { } result)
        {
            Show(result);
        }
        else if (State == KeyCheckState.Checking)
        {
            Text = l.Get(StringKeys.CheckChecking);
        }
    }

    public void Show(KeyCheckResult result)
    {
        _shown = result;
        (Text, State) = result switch
        {
            KeyCheckResult.Works => (l.Get(StringKeys.CheckWorks), KeyCheckState.Good),
            KeyCheckResult.Rejected => (l.Get(isToken ? StringKeys.CheckRejectedToken : StringKeys.CheckRejectedKey, serviceName), KeyCheckState.Bad),
            KeyCheckResult.Limited => (l.Get(StringKeys.CheckLimited), KeyCheckState.Warning),
            KeyCheckResult.Unreachable => (l.Get(StringKeys.CheckUnreachable, serviceName), KeyCheckState.Warning),
            _ => (l.Get(isToken ? StringKeys.CheckEmptyToken : StringKeys.CheckEmptyKey), KeyCheckState.Muted),
        };
    }

    public void Clear()
    {
        _shown = null;
        Text = string.Empty;
        State = KeyCheckState.None;
    }
}
