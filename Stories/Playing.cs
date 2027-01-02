namespace Stories;

/// <summary>Plays a quest of quests/: one at a time, row by row. Nothing else begins meanwhile.</summary>
public sealed partial class Story
{
    int _row;
    /// <summary>Where it is, from 0.</summary>
    public int Row => _row;
    Spot? _driveTo;                                         // where the player drives to
    bool _reached;
    /// <summary>The place that the quest leads to now, until the car is there.</summary>
    public Spot? DrivesTo => _driveTo;
    readonly List<(string What, Action Back, bool Stays)> _undo = new();

    public PlayedQuest? Playing { get; private set; }
    /// <summary>One was played to its end.</summary>
    public Action<PlayedQuest> Ends { get; init; } = _ => { };
    bool _wasDone;                                          // it was played to its end before
    /// <summary>What happens now in it.</summary>
    public QuestAction? Doing => _failed is { } f ? f.Then[f.At] : _passTo != null ? Passing : Playing?.Rows[_row].Action;
    int? _passTo;                                           // the row of the point that it begins at, while the rows above it are passed over
    static readonly QuestAction Passing = new Nothing();
    sealed class Nothing : QuestAction;
    /// <summary>It is on its way to the point that it begins at: nothing of it shows yet.</summary>
    public bool Passes => _passTo != null;
    /// <summary>While rows are passed over, before each: the game ends at once what takes time, such as a fade. True: all of it is there, and the car stands.</summary>
    public Func<bool> Hurry { get; init; } = () => true;
    /// <summary>A drive is passed over: the game puts the car where it led.</summary>
    public Action<System.Numerics.Vector2> Carry { get; init; } = _ => { };
    (QuestAction[] Then, int At, int Back)? _failed;
    readonly List<QuestWatch> _watches = new();
    readonly List<QuestBeside> _besides = new();
    readonly Dictionary<string, Action> _kept = new();
    /// <summary>What the game remembers when a point begins: calling what it gives puts it back there.</summary>
    public Func<Action>? Keep { get; init; }
    /// <summary>A quest shows something, so the car stands and the keys aren't for driving.</summary>
    public bool Stages => Doing is { Drives: false };
    internal bool Arrived => _reached;
    /// <summary>What a line has in place of {player}, or empty when nobody knows the name.</summary>
    public Func<string> Player { get; init; } = () => "";
    /// <summary>In a line: the player's name.</summary>
    public const string PlayerName = "{player}";
    /// <summary>A line of a quest is about to say the player's name. False: nobody knows it yet, and the game asks for it; the line waits and asks again every frame. Without a game a line says "you".</summary>
    public Func<bool> Names { get; init; } = () => true;
    string Named(string text) => !text.Contains(PlayerName) ? text : Player() is { Length: > 0 } name ? text.Replace(PlayerName, name) : text.Replace(", " + PlayerName, "").Replace(PlayerName, "you");
    /// <summary>For the actions of the game: what they act on.</summary>
    public object? Game { get; init; }

    /// <summary>From its first row, also again. from: or from the first row of this point, with all that the rows above it leave behind: the hour, the weather, the car and where it stands.</summary>
    public void Play(PlayedQuest quest, string? from = null)
    {
        quest = Dealt(quest);
        int row = from == null ? 0 : Array.FindIndex(quest.Rows, r => r.Point == from);
        if (row < 0) throw new ArgumentException($"{quest.Quest.Name} has no point '{from}': it has {string.Join(", ", Points(quest))}");
        Leave();
        _waiting.Clear();
        End();
        _wasDone = State(quest.Quest.Name) == QuestState.Done;
        _progress.Remove(quest.Quest.Name);
        if (Over == quest.Quest) Over = null;
        (Playing, Gained) = (quest, 0);
        if (row == 0) Enter(0);
        else (_row, _passTo) = (0, row);
        Changes++;
    }

    /// <summary>The points of a quest, in their order.</summary>
    public static IEnumerable<string> Points(PlayedQuest quest) => quest.Rows.Select(r => r.Point).Distinct();

    /// <summary>For trying a quest: it begins again at the point after the one that it is at (1), or at the one before (-1). At the last or the first point nothing happens.</summary>
    public void Skip(int points)
    {
        if (Playing is not { } quest) return;
        var all = Points(quest).ToList();
        int to = all.IndexOf(quest.Rows[_passTo ?? _row].Point) + points;
        if (to >= 0 && to < all.Count) Play(quest, all[to]);
    }

    /// <summary>The rows above the point that it begins at, one after the other, as far as the game is ready for the next. True: it is at the point.</summary>
    bool Pass()
    {
        while (_passTo is { } to)
        {
            if (!Hurry()) return false;
            if (_row == to)
            {
                _passTo = null;
                Again(to);
                break;
            }
            var (point, action) = Playing!.Rows[_row];
            if (_row == 0 || Playing.Rows[_row - 1].Point != point) _kept[point] = Keep?.Invoke() ?? (() => { });
            if (action is not QuestWatch) action.Pass(this);
            _row++;
        }
        return true;
    }

    internal void Driven(QuestActions.Drive to)
    {
        Lead(to);
        (_driveTo, _reached) = (null, true);
        Carry(to.Spot.Place);
    }

    /// <summary>Stops the quest that plays: everything is as it was before, and it counts as never begun this time.</summary>
    public void Leave()
    {
        if (Playing == null) return;
        var quest = Playing.Quest;
        Stop();
        End();
        if (_wasDone) _progress[quest.Name] = new() { State = QuestState.Done };
        else _progress.Remove(quest.Name);
        if (Current == quest) Current = Book.Quests.Find(q => Active(q) != null);
    }

    /// <summary>Before another game begins in this one: what the quest that plays changed is given back, and so is what a row changed that was tried without a quest.</summary>
    public void GiveBack()
    {
        if (Playing != null) Leave();
        else Stop();
    }

    /// <summary>next: another quest that begins now, or empty.</summary>
    internal void Finish(string next)
    {
        var (quest, played) = (Playing!.Quest, Playing);
        Stop(true);
        if (played.Opens is { EveryTime: true })
        {
            _times[quest.Name] = Times(quest.Name) + 1;
            CountToday(quest.Name);
        }
        Set(quest, QuestState.Done, null);
        Over = null;                                      // its last lines were the end
        Ends(played);
        if (next != "") Play(Book.Played.Find(q => q.Quest.Name == next)!);
    }

    void Stop(bool ends = false)
    {
        (Playing, _driveTo, _reached, Inside) = (null, null, false, null);
        (_failed, _passTo, Loaded) = (null, null, null);
        _tip = null;
        _watches.Clear();
        _besides.Clear();
        _kept.Clear();
        Shown.Clear();
        for (int i = _undo.Count - 1; i >= 0; i--) if (!ends || !_undo[i].Stays) _undo[i].Back();
        _undo.Clear();
        Changes++;
    }

    /// <summary>What gives back something that the quest changes. Only the first for each kind counts: later ones would come back to what the quest itself did.
    /// stays: only when the quest is left, and not when it ends.</summary>
    public void Undo(string what, Action back, bool stays = false)
    {
        int there = _undo.FindIndex(u => u.What == what);
        if (there < 0) _undo.Add((what, back, stays));
        else _undo[there] = _undo[there] with { Stays = stays };
    }

    /// <summary>Every frame.</summary>
    public void Step(float seconds)
    {
        SeeClock();
        if (!Pass()) return;
        while (Doing is { } now)
        {
            if (now.Drives && seconds > 0) foreach (var beside in _besides) beside.Driving(this, seconds);
            if (now.Drives) _driven += seconds;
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
        if (row == 0 || Playing.Rows[row - 1].Point != point)
        {
            _kept[point] = Keep?.Invoke() ?? (() => { });
            _watches.Clear();                                                   // a failure holds in its own point only
            _besides.Clear();
        }
        if (Talk is { Radio: true, Name: "" }) { End(); Changes++; }            // the drive is over, and so is what was said on the way
        if (action is QuestWatch watch) _watches.Add(watch);
        if (action is QuestBeside beside) _besides.Add(beside);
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

    /// <summary>How many rows with the action fail hold now, in the order of their rows.</summary>
    public int Watched => _watches.Count;

    /// <summary>For trying a quest: this one of them happens now, without the hit or the detour. Only on a drive.</summary>
    public void FailNow(int which)
    {
        if (Doing is { Drives: true }) Fail(_watches[which]);
    }

    void Then(QuestAction[] then, int at, int back)
    {
        _failed = (then, at, back);
        Changes++;
        then[at].Begin(this);
    }

    /// <summary>From this row on, with what the rows before it in its point watch.</summary>
    void Again(int row)
    {
        _watches.Clear();
        _besides.Clear();
        foreach (var (point, action) in Playing!.Rows.Take(row)) if (point == Playing.Rows[row].Point && action is QuestWatch watch) { _watches.Add(watch); watch.Begin(this); }
        foreach (var (point, action) in Playing!.Rows.Take(row)) if (point == Playing.Rows[row].Point && action is QuestBeside beside) { _besides.Add(beside); beside.Begin(this); }
        Enter(row);
    }

    internal void Tell(Talk talk) => Begin(talk);

    internal void Lead(QuestActions.Drive to)
    {
        (_driveTo, _reached) = (to.Spot, false);
        Time();
        _used.Remove(to.Spot);
        _progress[Playing!.Quest.Name] = new() { State = QuestState.Active, Step = Playing.Rows.Take(_row).Count(r => r.Action is QuestActions.Drive) };
        Current = Playing.Quest;
        Changes++;
    }

    /// <summary>With another book it goes on from the first row of the point that it is at.</summary>
    void PlayOn(StoryBook book)
    {
        if (Playing == null) return;
        if (_passTo is { } to) (_row, _passTo) = (to, null);                  // H on the way to a point: what is there of it stays, and the point begins
        var (name, point) = (Playing.Quest.Name, Playing.Rows[_row].Point);
        (_driveTo, _failed) = (null, null);
        int row = -1;
        if (book.Played.Find(q => q.Quest.Name == name) is { } found && Dealt(found, Playing.Customer) is { } again && (row = Array.FindIndex(again.Rows, r => r.Point == point)) >= 0) Playing = again;
        if (row < 0) Leave();
        else Again(row);
    }
}
