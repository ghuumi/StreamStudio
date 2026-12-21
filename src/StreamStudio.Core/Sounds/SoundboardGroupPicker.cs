using StreamStudio.Core.Common;
using StreamStudio.Core.Studio;

namespace StreamStudio.Core.Sounds;

/// <summary>A recording's optional destination on one soundboard. A new group can be made without leaving the recorder.</summary>
public sealed class SoundboardGroupPicker : INotifyChanged, IDisposable
{
    private readonly IStudioService _studio;
    private readonly string _boardId;
    private readonly Lock _gate = new();
    private string? _groupId;
    private bool _disposed;

    public SoundboardGroupPicker(IStudioService studio, string boardId, string? groupId = null)
    {
        ArgumentNullException.ThrowIfNull(studio);
        ArgumentException.ThrowIfNullOrWhiteSpace(boardId);
        _studio = studio;
        _boardId = boardId;
        _groupId = groupId is not null && studio.Current.Soundboards.FirstOrDefault(b => b.Id == boardId)?.Groups.Any(g => g.Id == groupId) == true ? groupId : null;
        _studio.Changed += OnStudioChanged;
    }

    public event EventHandler? Changed;

    public string BoardId => _boardId;

    public string? GroupId
    {
        get { lock (_gate) return _groupId; }
        set
        {
            lock (_gate)
            {
                if (_disposed || value is not null && _studio.Current.Soundboards.FirstOrDefault(b => b.Id == _boardId)?.Groups.Any(g => g.Id == value) != true) return;
                if (_groupId == value) return;
                _groupId = value;
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public IReadOnlyList<SoundboardGroupChoice> Choices
    {
        get
        {
            var board = _studio.Current.Soundboards.FirstOrDefault(b => b.Id == _boardId);
            var choices = new List<SoundboardGroupChoice> { new(null, SoundboardGroups.UnassignedLabel) };
            if (board is not null) choices.AddRange(SoundboardGroups.Choices(board));
            choices.Add(new(null, SoundboardGroups.NewGroupLabel, IsNew: true));
            return choices;
        }
    }

    public string? NameProblem(string? name) =>
        SoundboardGroups.NameProblem(_studio.Current.Soundboards.FirstOrDefault(b => b.Id == _boardId), name);

    public (SoundGroup? Group, string? Problem) Create(string name)
    {
        var result = SoundboardGroups.Create(_studio, _boardId, name);
        if (result.Group is { } group) GroupId = group.Id;
        return result;
    }

    private void OnStudioChanged(object? sender, StudioChangedEventArgs e)
    {
        if (e.Area is not (StudioAreas.Soundboards or StudioAreas.All)) return;
        lock (_gate)
        {
            if (_disposed) return;
            if (_groupId is not null && _studio.Current.Soundboards.FirstOrDefault(b => b.Id == _boardId)?.Groups.Any(g => g.Id == _groupId) != true)
                _groupId = null;
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
        }

        _studio.Changed -= OnStudioChanged;
    }
}
