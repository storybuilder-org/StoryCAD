using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.UI.Xaml;
using StoryCADLib.Services.Collaborator;
using StoryCADLib.Services.Messages;

namespace StoryCADLib.ViewModels;

/// <summary>
///     Collaborator #267: the line above an element's form that names what Collaborator was the last
///     to change there. Hidden when there is nothing to name.
/// </summary>
[Microsoft.UI.Xaml.Data.Bindable]
public class CollaboratorFieldsViewModel : ObservableRecipient
{
    private readonly AppState _appState;
    private StoryElement _element;
    private string _header = string.Empty;
    private Visibility _visibility = Visibility.Collapsed;

    public CollaboratorFieldsViewModel(AppState appState)
    {
        _appState = appState;
        Messenger.Register<CollaboratorFieldsViewModel, CollaboratorFieldsChangedMessage>(this, (vm, _) => vm.Refresh());
    }

    /// <summary>For example, "Collaborator was the last to change 3 things here".</summary>
    public string Header
    {
        get => _header;
        private set => SetProperty(ref _header, value);
    }

    /// <summary>Hidden when Collaborator was not the last to change anything here.</summary>
    public Visibility Visibility
    {
        get => _visibility;
        private set => SetProperty(ref _visibility, value);
    }

    /// <summary>One line for each: its name on the form, the workflow and the date.</summary>
    public ObservableCollection<string> Fields { get; } = [];

    /// <summary>Shows the line for an element; null for a page without one.</summary>
    public void Show(StoryElement element)
    {
        _element = element;
        Refresh();
    }

    /// <summary>Reads the open element again.</summary>
    public void Refresh()
    {
        var lines = CollaboratorText.CollaboratorValues(_element).Select(Describe).ToList();
        Header = lines.Count == 1
            ? "Collaborator was the last to change 1 thing here"
            : $"Collaborator was the last to change {lines.Count} things here";
        Visibility = lines.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (lines.SequenceEqual(Fields))
            return;
        Fields.Clear();
        foreach (var line in lines)
            Fields.Add(line);
    }

    private string Describe(CollaboratorText.Value value)
    {
        var name = FieldLabels.For(_element.ElementType, value.Property);
        if (value.Item != null)
            name += $": {FieldLabels.ForItem(value.Item, _appState.CurrentDocument?.Model)}";
        return $"{name} ({value.Record.Workflow}, {value.Record.Accepted.ToLocalTime():MMMM d, yyyy})";
    }
}
