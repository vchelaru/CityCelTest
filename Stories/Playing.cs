namespace Stories;

/// <summary>Plays a quest of quests/: one at a time, row by row. Nothing else begins meanwhile.</summary>
public sealed partial class Story
{
    int _row;
    /// <summary>Where it is, from 0.</summary>
    public int Row => _row;
    Spot? _driveTo;                                         // where the player drives to
    bool _reached;
    readonly List<(string What, Action Back)> _undo = new();

    public PlayedQuest? Playing { get; private set; }
    /// <summary>What happens now in it.</summary>
    public QuestAction? Doing => _failed is { } f ? f.Then[f.At] : Playing?.Rows[_row].Action;
    (QuestAction[] Then, int At, int Back)? _failed;
    readonly List<QuestWatch> _watches = new();
    readonly Dictionary<string, Action> _kept = new();
    /// <summary>What the game remembers when a point begins: calling what it gives puts it back there.</summary>
    public Func<Action>? Keep { get; init; }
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
        _failed = null;
        _watches.Clear();
        _kept.Clear();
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
        while (Doing is { } now)
        {
            if (now.Drives && _watches.Find(w => w.Failed(this, seconds)) is { } watch) Fail(watch);
            else if (!now.Step(this, seconds)) return;
            else if (_failed is not { } f) Enter(_row + 1);
            else if (f.At + 1 < f.Then.Length) Then(f.Then, f.At + 1, f.Back);
            else
            {
                _failed = null;
                _kept[Playing!.Rows[f.Back].Point]();
                Again(f.Back);
            }
            seconds = 0;
        }
    }

    void Enter(int row)
    {
        _row = row;
        Changes++;
        var (point, action) = Playing!.Rows[row];
        if (row == 0 || Playing.Rows[row - 1].Point != point) _kept[point] = Keep?.Invoke() ?? (() => { });
        if (action is QuestWatch watch) _watches.Add(watch);
        action.Begin(this);
    }

    void Fail(QuestWatch watch)
    {
        _driveTo = null;
        Inside = null;
        Shown.Clear();
        int own = Array.FindIndex(Playing!.Rows, r => r.Action == watch);
        Then(watch.Then, 0, Array.FindIndex(Playing.Rows, r => r.Point == Playing.Rows[own].Point));
    }

    void Then(QuestAction[] then, int at, int back)
    {
        _failed = (then, at, back);
        Changes++;
        then[at].Begin(this);
    }

    /// <summary>From this row on, with what the rows before it watch.</summary>
    void Again(int row)
    {
        _watches.Clear();
        foreach (var (_, action) in Playing!.Rows.Take(row)) if (action is QuestWatch watch) { _watches.Add(watch); watch.Begin(this); }
        Enter(row);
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
        (_driveTo, _failed) = (null, null);
        int row = -1;
        if (book.Played.Find(q => q.Quest.Name == name) is { } again && (row = Array.FindIndex(again.Rows, r => r.Point == point)) >= 0) Playing = again;
        if (row < 0) Leave();
        else Again(row);
    }
}
