using CommunityToolkit.Mvvm.ComponentModel;

namespace StoryCADLib.ViewModels.Tools;

/// <summary>
/// One row of the offer panel of the Copy Elements dialog (issue #1744): a linked character
/// that the target outline does not have, with the mark that says whether to copy it too.
/// </summary>
[Microsoft.UI.Xaml.Data.Bindable]
public class CopyOfferItem : ObservableObject
{
    private bool _isChecked = true;

    public CopyOfferItem(StoryElement character) => Character = character;

    /// <summary>The linked character in the source outline.</summary>
    public StoryElement Character { get; }

    public string Name => Character.Name;

    /// <summary>
    /// The name of the checkbox for a script. "Dave" alone also finds Dave's row in the
    /// source list, so the checkbox gets a name that nothing else on the dialog has.
    /// </summary>
    public string AutomationName => $"Also copy {Character.Name}";

    public bool IsChecked
    {
        get => _isChecked;
        set => SetProperty(ref _isChecked, value);
    }
}
