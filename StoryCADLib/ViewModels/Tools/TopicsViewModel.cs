using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using StoryCADLib.Models.Tools;

namespace StoryCADLib.ViewModels.Tools;

[Microsoft.UI.Xaml.Data.Bindable]
public class TopicsViewModel : ObservableRecipient
{
    private readonly ToolsData _toolsData;

    #region Fields

    private TopicModel _topic;
    private int _index;

    #endregion

    #region Properties

    private string _topicName;

    public string TopicName
    {
        get => _topicName;
        set
        {
            SetProperty(ref _topicName, value);
            LoadTopic(_topicName);
        }
    }

    private string _subTopicName;

    public string SubTopicName
    {
        get => _subTopicName;
        set => SetProperty(ref _subTopicName, value);
    }

    private string _subTopicNote;

    public string SubTopicNote
    {
        get => _subTopicNote;
        set => SetProperty(ref _subTopicNote, value);
    }

    #endregion

    #region ComboBox and ListBox sources

    public readonly ObservableCollection<string> TopicNames;
    public ObservableCollection<string> SubTopicNames;
    public ObservableCollection<string> SubTopicNotes;

    #endregion

    #region Public Methods

    public void LoadTopic(string topicName)
    {
        if (topicName == null || topicName.Equals(string.Empty))
        {
            return;
        } //Can't load topics that are null or empty.

        _topic = _toolsData.TopicsSource[TopicName];
        switch (_topic.TopicType)
        {
            case TopicTypeEnum.Notepad:
                if (_topic.Filename.Contains("Symbols.txt") || _topic.Filename.Contains("Bibliog.txt"))
                {
                    //Writes the content of Symbols.txt or Bibliog.txt to temp.
                    File.WriteAllText(_topic.Filename, ReadTopicResource(Path.GetFileName(_topic.Filename)));
                }

                // A local text file, not a URL, so this stays with the shell. iPadOS has no shell
                // that opens a file in another app. Later work: show the text inside StoryCAD.
                if (!OperatingSystem.IsIOS())
                {
                    Process.Start(new ProcessStartInfo { UseShellExecute = true, FileName = _topic.Filename });
                }
                break;
            case TopicTypeEnum.Inline:
                SubTopicNames.Clear();
                SubTopicNotes.Clear();
                foreach (var _model in _topic.SubTopics)
                {
                    SubTopicNames.Add(_model.SubTopicName);
                    SubTopicNotes.Add(_model.SubTopicNotes);
                }

                _index = 0;
                SubTopicName = SubTopicNames[0];
                SubTopicNote = SubTopicNotes[0];
                break;
        }
    }

    /// <summary>
    ///     The text of a topic file that is built into StoryCADLib, such as Bibliog.txt or Symbols.txt.
    /// </summary>
    internal static string ReadTopicResource(string fileName)
    {
        using var stream = typeof(TopicsViewModel).Assembly
            .GetManifestResourceStream("StoryCADLib.Assets.Install." + fileName);
        using StreamReader reader = new(stream);
        return reader.ReadToEnd();
    }

    public void NextSubTopic()
    {
        _index++;
        if (_index >= SubTopicNames.Count)
        {
            _index = 0;
        }

        SubTopicName = SubTopicNames[_index];
        SubTopicNote = SubTopicNotes[_index];
    }

    public void PreviousSubTopic()
    {
        _index--;
        if (_index < 0)
        {
            _index = SubTopicNames.Count - 1;
        }

        SubTopicName = SubTopicNames[_index];
        SubTopicNote = SubTopicNotes[_index];
    }

    #endregion

    #region Constructor

    public TopicsViewModel(ToolsData toolsData)
    {
        _toolsData = toolsData;
        TopicNames = new ObservableCollection<string>(_toolsData.TopicsSource.Keys);
        SubTopicNames = new ObservableCollection<string>();
        SubTopicNotes = new ObservableCollection<string>();

        TopicName = TopicNames[0];
        _topic = _toolsData.TopicsSource[TopicName];
        TopicName = _topic.TopicName;
    }

    #endregion
}
