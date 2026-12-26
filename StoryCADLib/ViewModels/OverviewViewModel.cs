using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using StoryCADLib.Services;
using StoryCADLib.Services.Collaborator;
using StoryCADLib.Services.Messages;
using StoryCADLib.Services.Navigation;
using StoryCADLib.Services.Outline;

namespace StoryCADLib.ViewModels;

/// <summary>
///     OverviewModel contains overview information for the entire story, such as title, author, and so on.
///     It's a good place to capture the original idea which prompted the story.
///     There is only one OverviewModel instance for each story. It's also the root of the Shell Page's
///     StoryExplorer TreeView.
/// </summary>
[Microsoft.UI.Xaml.Data.Bindable]
public class OverviewViewModel : ObservableRecipient, INavigable, ISaveable, IReloadable
{
    #region Fields

    private readonly ILogService _logger;
    private readonly AppState _appState;
    private StoryModel _storyModel;
    private bool _changeable; // process property changes for this story element
    private bool _changed; // this story element has changed

    // Premise synchronization fields

    // True if StoryProblem has been set, in which case any
    // Overview Premise changes must also be made to that
    // ProblemModel's Premise property.
    private bool _syncPremise;

    #endregion

    #region Properties

    // StoryElement data

    private Guid _uuid;

    public Guid Uuid
    {
        get => _uuid;
        set => SetProperty(ref _uuid, value);
    }

    private string _name;

    public string Name
    {
        get => _name;
        set
        {
            if (_changeable && _name != value) // Name changed?
            {
                _logger.Log(LogLevel.Info, $"Requesting Name change from {_name} to {value}");
                NameChangeMessage msg = new(_name, value);
                Messenger.Send(new NameChangedMessage(msg));
            }

            SetProperty(ref _name, value);
        }
    }

    private bool _isTextBoxFocused;

    public bool IsTextBoxFocused
    {
        get => _isTextBoxFocused;
        set => SetProperty(ref _isTextBoxFocused, value);
    }

    // Overview data

    private string _dateCreated;

    public string DateCreated
    {
        get => _dateCreated;
        set => SetProperty(ref _dateCreated, value);
    }

    private string _author;

    public string Author
    {
        get => _author;
        set => SetProperty(ref _author, value);
    }

    private string _dateModified;

    public string DateModified
    {
        get => _dateModified;
        set => SetProperty(ref _dateModified, value);
    }


    // Description property (migrated from StoryIdea)
    private string _description;

    public string Description
    {
        get => _description;
        set => SetProperty(ref _description, value);
    }

    // Concept data

    private string _concept;

    public string Concept
    {
        get => _concept;
        set => SetProperty(ref _concept, value);
    }

    // Premise data

    private string _premise;

    public string Premise
    {
        get => _premise;
        set => SetProperty(ref _premise, value);
    }

    private Guid _storyProblem; // The Guid of a Problem StoryElement

    public Guid StoryProblem
    {
        get => _storyProblem;
        set
        {
            // only try to load if it’s not Guid.Empty
            var candidate = value != Guid.Empty
                ? StoryElement.GetByGuid(value) as ProblemModel
                : null;

            // if we got one, use its Uuid; otherwise clear it
            var newGuid = candidate?.Uuid ?? Guid.Empty;
            var newSync = candidate != null;

            // update backing field and fire INotifyPropertyChanged
            if (SetProperty(ref _storyProblem, newGuid))
            {
                _syncPremise = newSync;
                OnPropertyChanged(nameof(_syncPremise));
            }
        }
    }


    private StoryElement _selectedProblem;

    public StoryElement SelectedProblem
    {
        get => _selectedProblem;
        set
        {
            var previousProblem = _storyProblem;
            // Premise text typed here belongs to the Problem linked so far; keep it there before
            // the new Problem's Premise replaces the box (#1422 review).
            if (_changeable && _syncPremise && previousProblem != Guid.Empty && _storyModel != null
                && value?.Uuid != previousProblem
                && StoryElement.GetByGuid(previousProblem, _storyModel) is ProblemModel previous)
            {
                previous.Premise = Premise ?? string.Empty;
            }

            if (SetProperty(ref _selectedProblem, value))
            {
                // Update StoryProblem GUID when SelectedProblem changes
                StoryProblem = _selectedProblem?.Uuid ?? Guid.Empty;
                // A user pick shows the chosen Problem's Premise; SaveModel would
                // otherwise copy the old Overview text over it (#1422).
                if (_changeable && _storyProblem != previousProblem)
                {
                    TakePremiseFromStoryProblem(previousProblem != Guid.Empty);
                }
            }
        }
    }

    // Structure data
    private string _storyType;

    public string StoryType
    {
        get => _storyType;
        set => SetProperty(ref _storyType, value);
    }

    private string _storyGenre;

    public string StoryGenre
    {
        get => _storyGenre;
        set => SetProperty(ref _storyGenre, value);
    }

    private string _viewpoint;

    public string Viewpoint
    {
        get => _viewpoint;
        set => SetProperty(ref _viewpoint, value);
    }

    private Guid _viewpointCharacter;

    public Guid ViewpointCharacter
    {
        get => _viewpointCharacter;
        set => SetProperty(ref _viewpointCharacter, value);
    }

    private StoryElement _selectedViewpointCharacter;

    public StoryElement SelectedViewpointCharacter
    {
        get => _selectedViewpointCharacter;
        set
        {
            if (SetProperty(ref _selectedViewpointCharacter, value))
            {
                // Update StoryProblem GUID when SelectedProblem changes
                ViewpointCharacter = _selectedViewpointCharacter?.Uuid ?? Guid.Empty;
            }
        }
    }

    private string _voice;

    public string Voice
    {
        get => _voice;
        set => SetProperty(ref _voice, value);
    }

    private string _literaryTechnique;

    public string LiteraryTechnique
    {
        get => _literaryTechnique;
        set => SetProperty(ref _literaryTechnique, value);
    }

    private string _tense;

    public string Tense
    {
        get => _tense;
        set => SetProperty(ref _tense, value);
    }

    private string _style;

    public string Style
    {
        get => _style;
        set => SetProperty(ref _style, value);
    }

    private string _structureNotes;

    public string StructureNotes
    {
        get => _structureNotes;
        set => SetProperty(ref _structureNotes, value);
    }

    private string _tone;

    public string Tone
    {
        get => _tone;
        set => SetProperty(ref _tone, value);
    }

    // Notes data

    private string _notes;

    public string Notes
    {
        get => _notes;
        set => SetProperty(ref _notes, value);
    }

    // The StoryModel is passed when OverviewPage is navigated to
    private OverviewModel _model;

    public OverviewModel Model
    {
        get => _model;
        set => _model = value;
    }

    #endregion

    #region Methods

    public void Activate(object parameter)
    {
        var param = parameter as OverviewModel;
        _logger.Log(LogLevel.Info, $"OverviewViewModel.Activate: parameter={param?.Name} (Uuid={param?.Uuid})");
        _changeable = false;  // Disable change tracking before setting Model
        _changed = false;
        Model = (OverviewModel)parameter;
        _logger.Log(LogLevel.Info, $"OverviewViewModel.Activate: Model set to {Model?.Name} (Uuid={Model?.Uuid})");
        LoadModel();
    }

    public void Deactivate(object parameter)
    {
        _logger.Log(LogLevel.Info, $"OverviewViewModel.Deactivate: Saving to Model={Model?.Name} (Uuid={Model?.Uuid})");
        SaveModel();
    }

    private void OnPropertyChanged(object sender, PropertyChangedEventArgs args)
    {
        // Ignore Model property changes - these happen during navigation, not user edits
        if (args.PropertyName == nameof(Model))
            return;

        if (_changeable)
        {
            if (!_changed)
            {
                _logger.Log(LogLevel.Info, $"OverviewViewModel.OnPropertyChanged: {args.PropertyName} changed");
            }

            _changed = true;
            ShellViewModel.ShowChange();
        }
    }

    private void LoadModel()
    {
        _changeable = false;
        _changed = false;

        _storyModel = _appState.CurrentDocument!.Model;
        Problems = _storyModel.StoryElements.Problems;
        Characters = _storyModel.StoryElements.Characters;

        Uuid = Model.Uuid;
        Name = Model.Name;
        DateCreated = Model.DateCreated;
        Author = Model.Author;
        DateModified = Model.DateModified;
        StoryType = Model.StoryType;
        StoryGenre = Model.StoryGenre;
        Viewpoint = Model.Viewpoint;
        ViewpointCharacter = Model.ViewpointCharacter;
        Voice = Model.Voice;
        LiteraryTechnique = Model.LiteraryDevice;
        Tense = Model.Tense;
        Style = Model.Style;
        Tone = Model.Tone;
        Style = Model.Style;
        StoryProblem = Model.StoryProblem;
        Description = Model.Description;
        Concept = Model.Concept;
        Premise = Model.Premise;
        StructureNotes = Model.StructureNotes;
        Notes = Model.Notes;

        _changeable = true;

        // Set UI-bound selection properties after enabling change tracking
        // These can trigger property cascades from UI binding updates
        var wasChangeable = _changeable;
        _changeable = false;
        SelectedViewpointCharacter = Characters.FirstOrDefault(p => p.Uuid == ViewpointCharacter);
        SelectedProblem = Problems.FirstOrDefault(p => p.Uuid == StoryProblem);
        TakePremiseFromStoryProblem(false);
        _changeable = wasChangeable;
    }

    /// <summary>
    /// The linked Story Problem owns the Premise. Show its text. When it has none,
    /// keep the Overview text only if no other Problem was linked before, so SaveModel
    /// moves that text into the Problem instead of erasing it.
    /// </summary>
    private void TakePremiseFromStoryProblem(bool hadPreviousProblem)
    {
        if (!_syncPremise || StoryProblem == Guid.Empty || _storyModel == null)
            return;
        if (StoryElement.GetByGuid(StoryProblem, _storyModel) is not ProblemModel problem)
            return;

        if (!string.IsNullOrEmpty(problem.Premise) || hadPreviousProblem)
        {
            Premise = problem.Premise ?? string.Empty;
        }
    }

    /// <summary>
    /// Show the Last Changed date a save wrote to the model, without marking the outline changed.
    /// </summary>
    public void RefreshDateModified()
    {
        if (Model == null)
            return;

        var was = _changeable;
        _changeable = false;
        DateModified = Model.DateModified;
        _changeable = was;
    }

    public void SaveModel()
    {
        try
        {
            if (Model != null) //ensure model isn't null.
            {
                // Story.Uuid is read-only and cannot be assigned
                Model.Name = Name ?? "";
                IsTextBoxFocused = false;
                Model.DateCreated = DateCreated ?? "";
                Model.Author = Author ?? "";
                // DateModified is not written back: only a save sets Last Changed.
                // A stale page value would otherwise undo the save's date.
                var previousStoryProblem = Model.StoryProblem;
                Model.StoryType = StoryType ?? "";
                Model.StoryGenre = StoryGenre ?? "";
                Model.Viewpoint = Viewpoint ?? "";
                Model.ViewpointCharacter = ViewpointCharacter;
                Model.Voice = Voice ?? "";
                Model.LiteraryDevice = LiteraryTechnique ?? "";
                Model.Style = Style ?? "";
                Model.Tense = Tense ?? "";
                Model.Style = Style ?? "";
                Model.Tone = Tone ?? "";
                Model.StoryProblem = StoryProblem;
                ApplySpineCategory();
                Model.Description = Description ?? "";
                Model.Concept = Concept ?? "";
                Model.Premise = Premise ?? "";
                if (_syncPremise)
                {
                    // Fix for issue #1154: Check if GUID exists in model before attempting sync
                    // This prevents errors during CloseFile when model has been reset
                    if (StoryProblem != Guid.Empty && _storyModel?.StoryElements?.StoryElementGuids != null)
                    {
                        if (StoryElement.GetByGuid(StoryProblem, _storyModel) is ProblemModel sync_problem)
                        {
                            sync_problem.Premise = Premise;
                            CollaboratorText.MatchPremiseRecords(Model, sync_problem);
                        }
                        else
                        {
                            _logger.Log(LogLevel.Warn,
                                $"Premise sync skipped – GUID {StoryProblem} is not a ProblemModel.");
                            StoryProblem = Guid.Empty;
                        }
                    }
                }

                Model.StructureNotes = StructureNotes ?? "";
                Model.Notes = Notes ?? "";

                // Collaborator #261: a new Story Problem gives its seated Characters their Story Role.
                if (Model.StoryProblem != previousStoryProblem
                    && _storyModel?.StoryElements?.StoryElementGuids != null
                    && _storyModel.StoryElements.StoryElementGuids.TryGetValue(Model.StoryProblem, out var newSpine)
                    && newSpine is ProblemModel newStoryProblem)
                {
                    StoryRoleRule.ApplySeats(_storyModel, newStoryProblem);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogException(LogLevel.Error,
                ex, $"Failed to save overview model - {ex.Message}");
        }
    }

    /// <summary>
    /// Collaborator #246: selecting a Spine on Overview writes ProblemCategory Story problem
    /// on that Problem. Clearing the picker does not change the old Problem's category.
    /// </summary>
    private void ApplySpineCategory()
    {
        if (StoryProblem == Guid.Empty || _storyModel == null)
            return;

        if (StoryElement.GetByGuid(StoryProblem, _storyModel) is not ProblemModel spine)
            return;

        if (!string.Equals(
                (spine.ProblemCategory ?? string.Empty).Trim(),
                OverviewModel.StoryProblemCategoryListValue,
                StringComparison.OrdinalIgnoreCase))
        {
            spine.ProblemCategory = OverviewModel.StoryProblemCategoryListValue;
        }
    }

    /// <summary>
    /// Collaborator #246: ProblemViewModel writes Overview.StoryProblem on category change.
    /// Copy that GUID onto the picker so the ComboBox does not keep the previous Problem.
    /// </summary>
    public void SyncPickerFromModel()
    {
        if (Model == null || Problems == null)
            return;

        var was = _changeable;
        _changeable = false;
        StoryProblem = Model.StoryProblem;
        SelectedProblem = Problems.FirstOrDefault(p => p.Uuid == StoryProblem);
        _changeable = was;
    }

    public void ReloadFromModel()
    {
        if (Model != null)
        {
            LoadModel();
        }
    }

    #endregion

    #region ComboBox ItemsSource collections

    public ObservableCollection<string> StoryTypeList;
    public ObservableCollection<string> GenreList;
    public ObservableCollection<string> ViewpointList;
    public ObservableCollection<string> LiteraryTechniqueList;
    public ObservableCollection<string> VoiceList;
    public ObservableCollection<string> TenseList;
    public ObservableCollection<string> StyleList;
    public ObservableCollection<string> ToneList;
    private ObservableCollection<StoryElement> _problems;

    public ObservableCollection<StoryElement> Problems
    {
        get => _problems;
        set => SetProperty(ref _problems, value);
    }

    private ObservableCollection<StoryElement> _characters;

    public ObservableCollection<StoryElement> Characters
    {
        get => _characters;
        set => SetProperty(ref _characters, value);
    }

    #endregion

    #region Constructor

    // Constructor for XAML compatibility - will be removed later
    public OverviewViewModel() : this(
        Ioc.Default.GetRequiredService<ILogService>(),
        Ioc.Default.GetRequiredService<AppState>())
    {
    }

    public OverviewViewModel(ILogService logger, AppState appState)
    {
        _logger = logger;
        _appState = appState;
        _storyModel = _appState.CurrentDocument.Model;

        try
        {
            Problems = _storyModel.StoryElements.Problems;
            Characters = _storyModel.StoryElements.Characters;
            StoryProblem = Problems[0].Uuid; // Set to "(none") (first Problem)
            ViewpointCharacter = Characters[0].Uuid; // Set to "(none") (first Character)


            var lists = Ioc.Default.GetService<ListData>()!.ListControlSource;
            StoryTypeList = lists["StoryType"];
            GenreList = lists["Genre"];
            ViewpointList = lists["Viewpoint"];
            LiteraryTechniqueList = lists["LiteraryTechnique"];
            VoiceList = lists["Voice"];
            TenseList = lists["Tense"];
            StyleList = lists["LiteraryStyle"];
            ToneList = lists["Tone"];
        }
        catch (Exception e)
        {
            _logger!.LogException(LogLevel.Fatal, e, "Error loading lists in Problem view model");
            Ioc.Default.GetService<Windowing>()!.ShowResourceErrorMessage();
        }

        DateCreated = string.Empty;
        Author = string.Empty;
        DateModified = string.Empty;
        StoryType = string.Empty;
        StoryGenre = string.Empty;
        LiteraryTechnique = string.Empty;
        Viewpoint = string.Empty;
        Style = string.Empty;
        Tone = string.Empty;
        Description = string.Empty;
        Concept = string.Empty;
        Premise = string.Empty;
        _syncPremise = false;
        StructureNotes = string.Empty;
        Notes = string.Empty;

        PropertyChanged += OnPropertyChanged;
    }

    #endregion
}
