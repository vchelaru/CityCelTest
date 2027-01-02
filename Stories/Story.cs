using System.Numerics;

namespace Stories;

/// <summary>
/// The talk that runs now, what talks have changed so far, and the quests. Everything else in the game goes through here: Start or Ask begins a talk,
/// State says how a quest stands. No graphics: what shows a talk calls Next when its line was read, or Pick when a choice was made.
/// </summary>
public sealed partial class Story
{
    internal const float Cell = 64;                       // meters; no spot reaches further, so the squares around the car have all that matter
    const float Stopped = .5f;                            // m/s
    // Nobody has to stop precisely to go on with a quest: from this speed down, and this far outside of the circle, it counts
    public const float Slow = 20 / 3.6f, Around = 4;      // m/s, m
    const float Ahead = 1.5f;                             // seconds before that a driver who is too fast is told so

    sealed class Progress { public QuestState State; public int Step; }

    readonly Dictionary<string, Progress> _progress = new();                    // by the quest's name, so that it outlives a new book
    readonly HashSet<string> _flags = new();
    readonly Queue<Talk> _waiting = new();
    readonly Dictionary<(int, int), List<Spot>> _spots = new();
    readonly List<Spot> _used = new();                    // since the car came there: what starts by itself does so once for each visit, and what the player has done there isn't offered again
    Action<int>? _picked;
    int _line;

    public Story(StoryBook book) => Book = book;

    /// <summary>With a new one (H) quests stay as they are, and a talk that runs begins again, so that a change to it shows.</summary>
    public StoryBook Book
    {
        get => _book;
        set
        {
            _book = value;
            _spots.Clear();
            foreach (var s in value.Spots) (_spots.TryGetValue(At(s.Place), out var list) ? list : _spots[At(s.Place)] = new()).Add(s);
            _used.Clear();
            Shown.Clear();
            Inside = null;
            _waiting.Clear();
            var name = _picked == null ? Talk?.Name : null;
            End();
            if (name != null && value.Talks.TryGetValue(name, out var again)) Begin(again);
            Quest? Now(Quest? old) => value.Quests.Find(q => q.Name == old?.Name);
            (Current, Over) = (Now(Current), Now(Over));
            PlayOn(value);
            Changes++;
        }
    }
    StoryBook _book = null!;

    /// <summary>Goes up with every new line and every change to a quest.</summary>
    public int Changes { get; private set; }

    // ------------------------------------------------------------ talks
    public Talk? Talk { get; private set; }
    /// <summary>Empty when nobody in particular speaks.</summary>
    public string Speaker { get; private set; } = "";
    public string Text { get; private set; } = "";
    /// <summary>How the speaker looks, in a word such as worried, or empty.</summary>
    public string Mood { get; private set; } = "";
    /// <summary>What can be answered to this line, or nothing.</summary>
    public IReadOnlyList<string> Choices => _choices;
    readonly List<string> _choices = new();
    readonly List<int> _leads = new();

    /// <summary>Begins a talk, or lets it wait for the end of the one that runs.</summary>
    public void Start(string talk)
    {
        if (!Book.Talks.TryGetValue(talk, out var t)) throw new ArgumentException($"there is no talk or radio '{talk}'");
        if (Talk == null) Begin(t);
        else _waiting.Enqueue(t);
    }

    /// <summary>A question that comes from code instead of the files. picked gets the number of the answer, from 0. False, and nothing happens, while a talk runs.</summary>
    public bool Ask(string speaker, string text, IEnumerable<string> answers, Action<int> picked)
    {
        if (Talk != null) return false;
        var choices = answers.Select(a => new Choice(a, 1, [])).ToArray();
        if (choices.Length is < 2 or > 4) throw new ArgumentException("a question has two to four answers");
        _picked = picked;
        Begin(new Talk("", false) { Lines = [new Say(speaker, text, choices)] });
        return true;
    }

    void Begin(Talk talk)
    {
        (Talk, _line) = (talk, 0);
        Run();
    }

    /// <summary>The line was read. Not for one with choices.</summary>
    public void Next()
    {
        if (Talk == null || _choices.Count > 0) return;
        _line++;
        Run();
    }

    /// <summary>choice: from 0.</summary>
    public void Pick(int choice)
    {
        if (Talk == null || choice < 0 || choice >= _choices.Count) return;
        var picked = _picked;
        _line = _leads[choice];
        Run();
        picked?.Invoke(choice);
    }

    /// <summary>Up to the next thing that somebody says.</summary>
    void Run()
    {
        _choices.Clear();
        _leads.Clear();
        Changes++;
        while (_line < Talk!.Lines.Length)
            switch (Talk.Lines[_line])
            {
                case Say say:
                    (Speaker, Text, Mood) = (say.Speaker, Yen(Named(say.Text)), say.Mood);
                    foreach (var c in say.Choices) if (Holds(c.If)) { _choices.Add(c.Text); _leads.Add(c.To); }
                    return;
                case Go go: _line = Holds(go.If) ? go.To : _line + 1; break;
                case Mark mark:
                    if (mark.On) _flags.Add(mark.Flag); else _flags.Remove(mark.Flag);
                    _line++;
                    break;
                case Change change:
                    Set(change.Quest, change.To, change.Step);
                    _line++;
                    break;
            }
        End();
        if (_waiting.TryDequeue(out var next)) Begin(next);
        else Step(0);                                      // at once, so that the box stays there between two lines of a quest
    }

    void End()
    {
        (Talk, Speaker, Text, Mood, _picked) = (null, "", "", "", null);
        _choices.Clear();
        _leads.Clear();
    }

    bool Holds(Term[] terms)
    {
        foreach (var t in terms)
        {
            bool is_ = t.Times is { } times ? Times(times.Quest) >= times.Least : t.Quest is { } q ? _progress.GetValueOrDefault(q.Name) is var p && (p?.State ?? QuestState.None) == t.State && (t.Step == null || p!.Step == t.Step) : _flags.Contains(t.Flag!);
            if (is_ == t.Not) return false;
        }
        return true;
    }

    // ------------------------------------------------------------ quests
    /// <summary>The active quest that shows while driving: the one that changed last, unless Follow chose another.</summary>
    public Quest? Current { get; private set; }
    /// <summary>The last one that was done or failed, for telling the player.</summary>
    public Quest? Over { get; private set; }

    public QuestState State(string quest) => _progress.GetValueOrDefault(quest)?.State ?? QuestState.None;
    /// <summary>What to do now, of an active quest.</summary>
    public Step? Active(Quest quest) => _progress.GetValueOrDefault(quest.Name) is { State: QuestState.Active } p ? quest.Steps[Math.Min(p.Step, quest.Steps.Length - 1)] : null;

    /// <summary>What the car carries for the active quests, the largest if there are several.</summary>
    public LoadSize? Carries
    {
        get
        {
            LoadSize? most = null;
            if (Playing != null) return Loaded;           // only what its own rows put there
            foreach (var quest in Book.Quests) if (Active(quest)?.Carries is { } size && !(size <= most)) most = size;
            return most;
        }
    }

    public void Follow(Quest quest)
    {
        if (Active(quest) == null) return;
        Current = quest;
        Changes++;
    }

    /// <summary>What a talk does with offer, start, advance, finish and fail. What makes no sense for the quest's state changes nothing: one that is over is only started anew after it failed.</summary>
    void Set(Quest quest, QuestState to, int? step)
    {
        if (!_progress.TryGetValue(quest.Name, out var p)) _progress[quest.Name] = p = new();
        bool active = p.State == QuestState.Active;
        if (to == QuestState.Offered && p.State != QuestState.None) return;
        if (to == QuestState.Active && step == 0 && (active || p.State == QuestState.Done)) return;
        if (to == QuestState.Active && step != 0 && !active) return;
        if (to is QuestState.Done or QuestState.Failed && p.State is QuestState.Done or QuestState.Failed) return;
        if (step == -1 && ++p.Step >= quest.Steps.Length) to = QuestState.Done;
        else if (step is >= 0) p.Step = step.Value;
        p.State = to;
        Changes++;
        if (to == QuestState.Active) Current = quest;
        if (to is not (QuestState.Done or QuestState.Failed)) return;
        Over = quest;
        if (Current == quest) Current = Book.Quests.Find(q => Active(q) != null);
    }

    // ------------------------------------------------------------ places
    static (int, int) At(Vector2 p) => ((int)MathF.Floor(p.X / Cell), (int)MathF.Floor(p.Y / Cell));

    /// <summary>The spots anywhere that wait for Enter as things are now: a place to go into, or a talk. The map has a sign for each.</summary>
    public IEnumerable<Spot> Waiting => Book.Spots.Where(s => s.Asks && There(s));

    /// <summary>What the map has a sign for as things are now: the spots that wait, and those that only mark a place, such as the player's home.</summary>
    public IEnumerable<Spot> Signs => Waiting.Concat(Book.Marks.Where(s => Holds(s.If)));

    /// <summary>The spots near the car that something can begin at now, except those for driving through.</summary>
    public readonly List<Spot> Shown = new();
    /// <summary>The one of them that the car is in, or about to be in, unless a talk runs.</summary>
    public Spot? Inside { get; private set; }
    /// <summary>The car is slow enough for it.</summary>
    public bool SlowEnough { get; private set; }
    /// <summary>Whether the car is on the same level as a spot. The story knows no heights.</summary>
    public Func<Spot, bool> Reaches = _ => true;

    /// <summary>Where the car was when Drive was called last.</summary>
    public Vector2 Car { get; private set; }

    /// <summary>Where the car is. Call it every frame while someone drives: it starts what starts by itself.</summary>
    public void Drive(Vector2 car, float speed)
    {
        Car = car;
        Inside = null;
        Shown.Clear();
        speed = MathF.Abs(speed);
        for (int i = _used.Count - 1; i >= 0; i--) if (Vector2.Distance(_used[i].Place, car) > _used[i].Radius + 2 * Around) _used.RemoveAt(i);
        Wait(car, speed);
        if (_spots.Count == 0 && _driveTo == null) return;
        bool roams = Playing?.Opens is { EveryTime: true };                      // a job: on its way the player can still buy gas or have the car repaired
        Spot? begins = null;
        float least = float.MaxValue;
        var (x, y) = At(car);
        const int seen = 2;                               // squares: a circle can be seen from two streets away
        if (_driveTo != null) Look(_driveTo);
        if (Playing == null || roams && _driveTo != null) for (int i = x - seen; i <= x + seen; i++)
            for (int j = y - seen; j <= y + seen; j++)
            {
                if (!_spots.TryGetValue((i, j), out var list)) continue;
                foreach (var spot in list) if (Playing == null || spot.Opens != null) Look(spot);      // nothing else can begin meanwhile
            }
        if (begins == null) return;
        Inside = null;
        _used.Add(begins);
        if (begins == _driveTo) (_driveTo, _reached) = (null, true);
        else if (begins.Talk != null) Begin(begins.Talk);
        else if (begins.Advances != null) Set(begins.Advances, QuestState.Active, -1);

        void Look(Spot spot)
        {
            bool used = _used.Contains(spot);
            if (used || !There(spot)) return;               // what was done there has no circle until the car has left: a circle is only where something can begin
            if (!spot.Driving) Shown.Add(spot);
            if (Talk != null && !(Talk.Radio && spot == _driveTo)) return;         // a line that is said on the way doesn't keep the drive from ending
            float far = Vector2.Distance(spot.Place, car) - spot.Radius;
            if (spot.Driving)
            {
                if (far <= 0) begins ??= spot;
                return;
            }
            bool slow = speed < (spot.Asks ? Stopped : Slow), there = far <= (spot.Asks ? 0 : Around);
            if (there && !Reaches(spot)) return;
            if (there && slow && !spot.Asks) begins ??= spot;
            else if (far < least && (there || !slow && !spot.Asks && far <= Around + speed * Ahead)) (least, Inside, SlowEnough) = (far, spot, slow);
        }
    }

    /// <summary>The player has done there what it is for, such as sleeping: it isn't offered again until the car has left its circle.</summary>
    public void Use(Spot spot)
    {
        if (!_used.Contains(spot)) _used.Add(spot);
        if (Inside == spot) Inside = null;
    }

    /// <summary>
    /// The player slept in this bed and wakes up: a new visit of where the car stands. What waits there for the morning begins, though the car never left since the evening,
    /// when a drive ended there or something was offered. Only the bed itself isn't offered again at once.
    /// </summary>
    public void Wake(Spot? bed)
    {
        _used.RemoveAll(s => s.OfStep);
        if (bed != null) Use(bed);
    }

    /// <summary>
    /// For the recording, so that a circle that does nothing and a quest that doesn't begin explain themselves: every circle near the car with what it is there for ("in": Enter works now,
    /// "fast": the car has to stop first, "closed", "level": the car is above or below it, "near"), the spots where the car stands that have no circle because they were used,
    /// and the quests that wait where the car stands with what keeps each from beginning.
    /// </summary>
    public string Circles()
    {
        var text = new System.Text.StringBuilder("shown=\"");
        foreach (var s in Shown)
            text.Append(s == Shown[0] ? "" : "; ").Append(s.Name).Append(' ').Append(Vector2.Distance(s.Place, Car) > s.Radius ? "near" : !Reaches(s) ? "level" : !IsOpen(s) ? Closes(s) ? "closed, says so" : "closed" : Inside != s ? "idle" : SlowEnough ? "in" : "fast")
                .Append(s.Terms == "" ? "" : $" if {s.Terms}");
        text.Append("\" used=\"").AppendJoin("; ", _used.Where(s => s.Asks && Vector2.Distance(s.Place, Car) <= s.Radius).Select(s => s.Name));
        text.Append("\" waits=\"").AppendJoin("; ", _waits.Where(q => Vector2.Distance(q.Opens!.Spot.Place, Car) <= q.Opens.Spot.Radius + Around && (q.Opens.EveryTime || State(q.Quest.Name) != QuestState.Done))
            .Select(q => $"{q.Quest.Name} {(Playing != null ? "a quest plays" : !Opens(q) ? $"waits for {q.Opens!.Text}" : _used.Contains(q.Opens!.Spot) ? "this visit is used" : "begins")}"));
        return text.Append('"').ToString();
    }

    /// <summary>The driver wants what begins where the car stands. The spot, whose talk runs now or whose place is to be opened, or null when there is nothing, or when it is closed.</summary>
    public Spot? Enter()
    {
        if (Talk != null || !SlowEnough || Inside is not { Asks: true } spot) return null;
        if (!IsOpen(spot))
        {
            if (!Closes(spot)) return null;
            Use(spot);
            Begin(ClosedTalk(spot));
            return null;
        }
        Inside = null;
        if (Offers(spot) is { } quest) Begin(quest);
        else if (spot.Talk != null)
        {
            Begin(spot.Talk);
            Use(spot);                                    // a shop or a job can be wanted again at once: who left it by mistake needn't drive away first
        }
        return spot;
    }
}
