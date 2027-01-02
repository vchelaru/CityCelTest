using System.Globalization;
using Stories;

namespace CityCelTest;

/// <summary>
/// A moment of the game with a name, from states.txt, for a picture of it or to try it at once: where the car stands, the hour, the mode, the money, and one thing that shows.
/// "citycli state &lt;name&gt;" takes its picture, and the game begins in it with --state &lt;name&gt;.
/// </summary>
public sealed record GameState(string Name)
{
    /// <summary>Written on its picture.</summary>
    public string Label { get; private set; } = Name.Replace('_', ' ');
    /// <summary>A place as talks/ writes it, or "mark 12". Null: where a game begins.</summary>
    public string? Place { get; private set; }
    public double? Hour { get; private set; }
    /// <summary>One of clouds.txt, or null: that of a new game.</summary>
    public string? Weather { get; private set; }
    /// <summary>Story Mode, or Free Mode.</summary>
    public bool Story { get; private set; } = true;
    /// <summary>Null: what the mode begins with.</summary>
    public long? Money { get; private set; }
    public string[] Finished { get; private set; } = [];
    /// <summary>offer, quest, paid, wrap-up, esc, or "" for nothing but the drive.</summary>
    public string Shows { get; private set; } = "";
    /// <summary>The quest, or the title of a wrap-up.</summary>
    public string What { get; private set; } = "";
    public string? Point { get; private set; }
    public long Paid { get; private set; }
    public long Repairs { get; private set; }

    public static string File => Path.Combine(CityFiles.Root, "states.txt");
    public static GameState[] Read() => System.IO.File.Exists(File) ? Parse(System.IO.File.ReadAllText(File)) : [];
    public static GameState Read(string name) => Read() is var all && all.FirstOrDefault(s => s.Name == name) is { } found ? found
        : throw new FormatException($"states.txt has no state '{name}'. It has: {string.Join(", ", all.Select(s => s.Name))}");

    const string Showing = "write shows offer <quest>, shows quest <name> at <point>, shows paid <yen>, shows wrap-up <title> <paid> <repairs>, or shows esc";

    public static GameState[] Parse(string text)
    {
        var all = new List<GameState>();
        var lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line == "" || line.StartsWith('#')) continue;
            var (word, rest) = line.Split(' ', 2, StringSplitOptions.TrimEntries) is [var a, var b] ? (a, b) : (line, "");
            FormatException Wrong(string how) => new($"states.txt:{i + 1}: '{line}': {how}");
            long Yen(string number) => long.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out long yen) ? yen : throw Wrong($"'{number}' is no amount of yen, such as 3990");
            if (word == "state")
            {
                if (rest == "" || rest.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('_' or '-'))) throw Wrong("a name has letters, digits, _ and -");
                if (all.Exists(s => s.Name == rest)) throw Wrong("there is a state with this name already");
                all.Add(new(rest));
                continue;
            }
            if (all.LastOrDefault() is not { } now) throw Wrong("a state begins with state <name>");
            if (rest == "") throw Wrong("something is missing after the first word");
            switch (word)
            {
                case "label": now.Label = rest; break;
                case "at": now.Place = rest; break;
                case "hour": now.Hour = Hours.Clock(rest) ?? throw Wrong("write an hour such as 9:30"); break;
                case "weather": now.Weather = rest; break;
                case "mode": now.Story = rest == "story" || (rest == "free" ? false : throw Wrong("write mode story or mode free")); break;
                case "money": now.Money = Yen(rest); break;
                case "finished": now.Finished = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries); break;
                case "shows":
                    if (now.Shows != "") throw Wrong("one thing shows at most");
                    var w = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    now.Shows = w[0];
                    if (w is ["esc"]) { }
                    else if (w is ["offer", var offered]) now.What = offered;
                    else if (w is ["quest", var quest, "at", var point]) (now.What, now.Point) = (quest, point);
                    else if (w is ["paid", var paid]) now.Paid = Yen(paid);
                    else if (w is ["wrap-up", _, .., var pays, var repairs] && w.Length > 3) (now.What, now.Paid, now.Repairs) = (string.Join(' ', w[1..^2]), Yen(pays), Yen(repairs));
                    else throw Wrong(Showing);
                    break;
                default: throw Wrong("a line begins with state, label, at, hour, weather, mode, money, finished or shows");
            }
        }
        return [.. all];
    }
}

public sealed partial class CityGame
{
    GameState? _toShow;                                                          // the car is on its way there, and then it shows what it has to
    bool _certain;                                                              // in a state: what is picked by chance is the first, so that each picture shows the same
    MarkWeather? _weatherAtStart;

    /// <summary>"day 18" in the line "weather" of a state: that day of the weather that changes by itself, at the hour of the state.</summary>
    static int? PlanDay(string weather) => weather.Split(' ') is ["day", var n] && int.TryParse(n, out int day) && day >= 1 ? day : null;
    /// <summary>The state that was asked for isn't there yet.</summary>
    internal bool StateComes => _toShow != null;

    /// <summary>Nothing of what was before is left: no window, no plate, no other car, no money, and the weather of a new game.</summary>
    void Clean()
    {
        _story.Leave();
        _pause.Show(false);
        LeaveShop();
        ShowCars(false);
        _storyView.Clean();
        _dashboard.Gain(0);
        _free = _worldMap.Open = _hazePanel.Open = _cloudPanel.Open = false;
        (Destination, _toRoad, _toShow, _certain) = (null, null, null, false);
        (_dark, _darkTo) = (0, 0);
        if (_weatherAtStart is { } weather) Restore(weather);
        _weatherAtStart = null;
        _changing = null;
        _justDriving = _storyMode = false;
        TakePurse();
        Recolor();
        TellPaint();
        TellLoad();
        if (_driven != _first) Change(_first);
    }

    /// <summary>The game goes to this state, as one that has just started. A place or a quest that isn't there is a FormatException, before anything has changed.</summary>
    internal void Load(GameState state)
    {
        ZMark? mark = null;
        System.Numerics.Vector2? at = null;
        if (state.Place is { } place)
        {
            if (place.StartsWith("mark ")) mark = ZMark.Read().FirstOrDefault(m => $"mark {m.Number}" == place) ?? throw new FormatException($"state {state.Name}: marks.txt has no {place}");
            else at = _source.Regions.Select(r => StoryPlaces.Find(r.Plan, place)).FirstOrDefault(p => p != null) ?? throw new FormatException($"state {state.Name}: no map has the place '{place}'");
        }
        if (state.Weather is { } sky && PlanDay(sky) == null && !_cloudPlan!.Weathers.ContainsKey(sky)) throw new FormatException($"state {state.Name}: clouds.txt has no weather '{sky}': write {string.Join(", ", _cloudPlan.Weathers.Keys)}, or 'day 18' for that day of the weather that changes by itself");
        var played = StoryPlaces.Played().ToHashSet();
        if (state.Finished.Concat(state.Shows is "offer" or "quest" ? [state.What] : []).FirstOrDefault(q => !played.Contains(q)) is { } unknown) throw new FormatException($"state {state.Name}: there is no quest '{unknown}' in quests/");

        AsNew();
        _certain = true;
        Name("Alex");
        if (state.Story) ForMode(true); else FreeMode();
        _story.Remember(state.Finished);
        if (state.Shows == "quest" && !Stories.Story.Points(_story.Book.Played.Find(q => q.Quest.Name == state.What)!).Contains(state.Point!)) throw new FormatException($"state {state.Name}: {state.What} has no point '{state.Point}'");
        if (state.Money is { } yen) _purse.Be(yen);
        _weatherAtStart = Weather;
        if (state.Weather is { } under && PlanDay(under) == null) Blows(under);
        else if (mark?.Weather is { } seen) Restore(seen);
        if ((state.Hour ?? mark?.Hour) is { } hour) At(hour);
        if (state.Weather is { } plan && PlanDay(plan) is { } day) PlanWeather(day);
        if (mark != null)
        {
            Put(new(mark.Car.X, mark.Car.Y), mark.Car.Z * MathF.PI / 180, "test");
            _free = true;
            _fly.LookAt(mark.Eye, mark.Eye + mark.Way);
        }
        else if (at is { } there) CarryTo(there);
        else ToStart();
        _toShow = state;
    }

    /// <summary>In every frame that somebody drives: once the car is there and the land around it too.</summary>
    void ShowState()
    {
        if (_toShow is not { } state || Cover > 0 || Darkens || !AllThere) return;
        _toShow = null;
        var quest = _story.Book.Played.Find(q => q.Quest.Name == state.What);
        switch (state.Shows)
        {
            case "offer": _story.Begin(quest!); break;
            case "quest": PlayQuest(quest!, state.Point); break;
            case "paid": Earn(state.Paid); break;
            case "wrap-up": _storyView.WrapUp(state.What, state.Paid, state.Repairs); break;
            case "esc": _pause.Show(true); break;
        }
    }
}
