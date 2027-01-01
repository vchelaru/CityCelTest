namespace Stories;

/// <summary>Plays a quest of quests/: one at a time, row by row. Nothing else begins meanwhile.</summary>
public sealed partial class Story
{
    int _row;
    Spot? _driveTo;                                         // where the player drives to
    bool _reached;
    readonly List<(string What, Action Back)> _undo = new();

    public PlayedQuest? Playing { get; private set; }
    /// <summary>What happens now in it.</summary>
    public QuestAction? Doing => Playing?.Rows[_row].Action;
    /// <summary>A quest shows something, so the car stands and the keys aren't for driving.</summary>
    public bool Stages => Doing is { Drives: false };
    internal bool Arrived => _reached;
    /// <summary>For the actions of the game: what they act on.</summary>
    public object? Game { get; init; }

    /// <summary>From its first row, also again.</summary>
    public void Play(PlayedQuest quest)
    {
        Leave();
        _waiting.Clear();
        End();
        _progress.Remove(quest.Quest.Name);
        if (Over == quest.Quest) Over = null;
        Playing = quest;
        Enter(0);
    }

    /// <summary>Stops the quest that plays: everything is as it was before, and it counts as never begun.</summary>
    public void Leave()
    {
        if (Playing == null) return;
        var quest = Playing.Quest;
        Stop();
        End();
        _progress.Remove(quest.Name);
        if (Current == quest) Current = Book.Quests.Find(q => Active(q) != null);
    }

    internal void Finish()
    {
        var quest = Playing!.Quest;
        Stop();
        Set(quest, QuestState.Done, null);
        Over = null;                                      // its last lines were the end
    }

    void Stop()
    {
        (Playing, _driveTo, _reached, Inside) = (null, null, false, null);
        Shown.Clear();
        for (int i = _undo.Count - 1; i >= 0; i--) _undo[i].Back();
        _undo.Clear();
        Changes++;
    }

    /// <summary>What gives back something that the quest changes. Only the first for each kind counts: later ones would come back to what the quest itself did.</summary>
    public void Undo(string what, Action back)
    {
        if (!_undo.Exists(u => u.What == what)) _undo.Add((what, back));
    }

    /// <summary>Every frame.</summary>
    public void Step(float seconds)
    {
        while (Doing is { } now && now.Step(this, seconds))
        {
            Enter(_row + 1);
            seconds = 0;
        }
    }

    void Enter(int row)
    {
        _row = row;
        Changes++;
        Doing!.Begin(this);
    }

    internal void Tell(Talk talk) => Begin(talk);

    internal void Lead(QuestActions.Drive to)
    {
        (_driveTo, _reached) = (to.Spot, false);
        _used.Remove(to.Spot);
        _progress[Playing!.Quest.Name] = new() { State = QuestState.Active, Step = Playing.Rows.Take(_row).Count(r => r.Action is QuestActions.Drive) };
        Current = Playing.Quest;
        Changes++;
    }

    /// <summary>With another book it goes on from the first row of the point that it is at.</summary>
    void PlayOn(StoryBook book)
    {
        if (Playing == null) return;
        var (name, point) = (Playing.Quest.Name, Playing.Rows[_row].Point);
        _driveTo = null;
        int row = -1;
        if (book.Played.Find(q => q.Quest.Name == name) is { } again && (row = Array.FindIndex(again.Rows, r => r.Point == point)) >= 0) Playing = again;
        if (row < 0) Leave();
        else Enter(row);
    }
}
