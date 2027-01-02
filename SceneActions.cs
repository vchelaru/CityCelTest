using System.Globalization;
using Daylight;
using Stories;

namespace CityCelTest;

/// <summary>What the game does in a quest of quests/: the words of the column action that aren't in QuestActions, and a class for each.</summary>
public static class SceneActions
{
    static readonly (string Word, Func<QuestRow, QuestAction> Make)[] Kinds =
        [("weather", r => new Weather(r)), ("hour", r => new Hour(r)), ("traffic", r => new Traffic(r)), ("lights", r => new Lights(r)), ("fade", r => new Fade(r)), ("look", r => new Look(r)), ("car", r => new Car(r)), ("ask", r => new Ask(r)), ("repair", r => new Repair(r)), ("fail", Fail), ("open", r => new QuestActions.Open(r, Measures, Facts, FactsOf)), ("refuse", r => new QuestActions.Refuse(r, Measures, Facts, FactsOf)),
            ("say once", r => new QuestActions.SayOnce(r, Measures, Facts, FactsOf)), ("end if", r => new QuestActions.EndIf(r, Measures, Facts, FactsOf))];

    /// <summary>What a quest can wait for with open: "damage over 40".</summary>
    static readonly Dictionary<string, QuestMeasure> Measures = new() { ["damage"] = new("percent", 0, 100, s => Game(s).DamagePercent), [QuestTerms.Times] = QuestTerms.TimesPlayed, [$"{QuestTerms.Times} {QuestTerms.Today}"] = QuestTerms.TimesPlayedToday };

    /// <summary>What can be so or not: "can pay the repair", "can't pay the repair".</summary>
    static readonly Dictionary<string, Func<Story, bool>> Facts = new() { ["can pay the repair"] = s => Game(s).CanPayRepair };

    /// <summary>What can be so or not of something: "the car is Pizza blue", "the car isn't Pizza blue", with a look of paint.txt, for the car that the player drives.</summary>
    static readonly Dictionary<string, QuestFactOf> FactsOf = new() { ["the car is"] = new("look", (s, look) => Game(s).LookWorn == look, NoLook) };

    /// <summary>Every condition that open, refuse, say once and end if can have, as it is written.</summary>
    public static string Conditions => QuestTerms.Words(Measures, Facts, FactsOf);

    /// <summary>The names that a car's paint can have: the looks of paint.txt and those that the cars come with. They are read when a row asks.</summary>
    public static List<string> Looks()
    {
        var plan = PaintPlan.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "paint.txt")), CityFiles.Colors());
        return plan.Looks.Select(l => l.Name).Concat(plan.Cars.Values).Distinct().ToList();
    }

    static string? NoLook(string name) => Looks() is var looks && looks.Contains(name) ? null : $"there is no look '{name}' in paint.txt: write {string.Join(", ", looks)}";

    /// <summary>Adds the quests of the folder quests/ to the book. The places are those that the plans of the towns name.</summary>
    public static void Read(StoryBook book, IEnumerable<CityGen.Plan> towns) =>
        PlayedQuest.Read(book, StoryPlaces.Quests(), QuestActions.Kinds.Concat(Kinds.Select(k => KeyValuePair.Create(k.Word, k.Make))).ToDictionary(k => k.Key, k => k.Value), towns.SelectMany(StoryPlaces.Named).ToDictionary(p => p.Name));

    static CityGame Game(Story story) => (CityGame)story.Game!;

    /// <summary>"in 2" as in and 2. The number can be left out.</summary>
    static (string Word, float Seconds) Timed(string text, float seconds) => text.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) switch
    {
        [var word, var time] => (word, QuestRow.Seconds(time)),
        [var word] => (word, seconds),
        _ => ("", seconds),
    };

    // ------------------------------------------------------------ what can go wrong
    static readonly (string Words, string Unit, Func<float, Func<CityGame, Func<float, bool>>> Make)[] Fails = [("hit over", "percent of damage", HitOver), ("off the way over", "meters", OffTheWay)];

    /// <summary>details: "hit over 5: Careful! Please drive safely." What happened, from how much on, and what is said then. who: says it. The point of the row begins again.</summary>
    static QuestAction Fail(QuestRow row)
    {
        string how = $"write {string.Join(" or ", Fails.Select(f => $"'{f.Words} <{f.Unit}>: <what is said then>'"))}";
        var (what, line) = row.Details.Split(':', 2, StringSplitOptions.TrimEntries) is [var a, var b] ? (a, b) : throw new FormatException($"'{row.Details}' doesn't say when it fails: {how}");
        foreach (var f in Fails)
            if (what.StartsWith(f.Words + " ") && float.TryParse(what[f.Words.Length..], CultureInfo.InvariantCulture, out float most) && most >= 0)
                return new Watch(f.Make(most), [new Fade(row with { Details = "out 0.6" }), QuestActions.Kinds["say"](row with { Details = line })]);
        throw new FormatException($"'{what}' is nothing that can fail: {how}");
    }

    /// <summary>begin: gives what is asked in every frame of the drive, new each time that the point begins.</summary>
    sealed class Watch(Func<CityGame, Func<float, bool>> begin, QuestAction[] then) : QuestWatch
    {
        Func<float, bool> _failed = _ => false;
        public override QuestAction[] Then => then;
        public override void Begin(Story story) => _failed = begin(Game(story));
        public override bool Failed(Story story, float seconds) => _failed(seconds);
    }

    /// <summary>So much damage in one accident, in the percent that the game shows. Its hits come one soon after the other.</summary>
    static Func<CityGame, Func<float, bool>> HitOver(float most) => game =>
    {
        const float over = 1;                                               // second without more damage, and an accident is over
        var (before, last, still) = (game.DamagePercent, game.DamagePercent, 0f);
        return seconds =>
        {
            int now = game.DamagePercent;
            (last, still) = (now, now == last ? still + seconds : 0);
            if (still > over || now < before) before = now;                 // less: it was repaired
            return now - before > most;
        };
    };

    /// <summary>So far from the way that was shown first. The line on the map finds a new one when the player leaves it.</summary>
    static Func<CityGame, Func<float, bool>> OffTheWay(float most) => game =>
    {
        System.Numerics.Vector2[]? way = null;
        return _ =>
        {
            way ??= game.WayOfQuest();
            var at = game.Car.InWorld;
            return way != null && FarFrom(way, at) > most;
        };
    };

    static float FarFrom(System.Numerics.Vector2[] way, System.Numerics.Vector2 at)
    {
        float least = float.MaxValue;
        for (int i = 1; i < way.Length; i++)
        {
            var (a, d) = (way[i - 1], way[i] - way[i - 1]);
            float share = d == default ? 0 : Math.Clamp(System.Numerics.Vector2.Dot(at - a, d) / d.LengthSquared(), 0, 1);
            least = Math.Min(least, System.Numerics.Vector2.DistanceSquared(at, a + d * share));
        }
        return MathF.Sqrt(least);
    }

    /// <summary>details: a weather of clouds.txt.</summary>
    sealed class Weather : QuestAction
    {
        readonly string _name;
        public Weather(QuestRow row)
        {
            var known = CloudPlan.Parse(File.ReadAllText(Path.Combine(CityFiles.Root, "clouds.txt"))).Weathers.Keys;
            _name = known.Contains(row.Details) ? row.Details : throw new FormatException($"there is no weather '{row.Details}' in clouds.txt: write {string.Join(", ", known)}");
        }
        public override void Begin(Story story) => Game(story).SetWeather(_name);
    }

    /// <summary>details: name. The player types it, and {player} in a line is that from then on.</summary>
    internal sealed class Ask(QuestRow row) : QuestAction, IAsks
    {
        public string What => _what;
        readonly string _what = row.Details == "name" ? row.Details : throw new FormatException($"'{row.Details}' is nothing to ask: write name");
        bool _told;
        public override void Begin(Story story) => _told = false;
        public override void Pass(Story story) { }
        public override bool Step(Story story, float seconds)
        {
            if (!_told && !Game(story).Pause.Open) Game(story).AskName(() => _told = true);       // again, when the window was closed without a name
            return _told;
        }
    }

    /// <summary>details: free or paid, and the screen of the repair shop opens for the car where it stands: one repair costs nothing, or the player pays. The next row comes when the player leaves it.
    /// Or done: the car is whole at once, and somebody else has paid.</summary>
    internal sealed class Repair : QuestAction
    {
        public Repair(QuestRow row) { if ((_how = row.Details) is not ("free" or "paid" or "done")) throw new FormatException($"'{row.Details}' is no repair: write free, paid or done"); }
        readonly string _how;
        public override void Begin(Story story)
        {
            if (_how == "done") Game(story).RepairDone();
            else Game(story).RepairShop(_how == "free");
        }
        public override void Pass(Story story) { if (_how == "done") Begin(story); }
        public override bool Step(Story story, float seconds) => !Game(story).QuestShop;
    }

    /// <summary>details: "23:30". The clock stands still there until the quest ends. With "9:00, goes on" it stays that hour at the end, and only a quest that is left gives the old one back.
    /// With "17:00, 18:20 at arrival" the hour moves with the way of the next drive, whatever time the player takes: 17:00 where it begins, 18:20 where it ends, and it stays that afterwards.</summary>
    sealed class Hour : QuestAction
    {
        readonly double _hour;
        readonly double? _arrives;
        readonly bool _stays;
        public Hour(QuestRow row)
        {
            const string arrival = " at arrival";
            var w = row.Details.Split(',', StringSplitOptions.TrimEntries);
            var bad = new FormatException($"'{row.Details}' is no time: write it as 23:30, as '9:00, goes on' when the day goes on from there after the quest, or as '17:00, 18:20 at arrival' when it gets later along the next drive");
            _hour = w.Length is 1 or 2 && Clock(w[0]) is { } hour ? hour : throw bad;
            if (w is [_, var then] && then.EndsWith(arrival)) _arrives = Clock(then[..^arrival.Length].Trim()) is { } later && later > _hour ? later : throw bad;
            else if (w.Length == 2 && w[1] != "goes on") throw bad;
            _stays = w.Length == 2;
        }
        // spreadsheet programs like to add the seconds
        static double? Clock(string text) => Day.Clock(text) ?? (TimeOnly.TryParseExact(text, "H:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t.ToTimeSpan().TotalHours : null);
        public override void Begin(Story story) => Game(story).HoldHour(_hour, _stays, _arrives);
    }

    /// <summary>details: none or normal.</summary>
    sealed class Traffic(QuestRow row) : QuestAction
    {
        readonly bool _none = row.Details is "none" or "normal" ? row.Details == "none" : throw new FormatException($"'{row.Details}' is no traffic: write none or normal");
        public override void Begin(Story story) => Game(story).SetTraffic(!_none);
    }

    /// <summary>details: off, and the windows of the place and around it are dark, or on, and the ground floor of the house at the place is lit.</summary>
    internal sealed class Lights(QuestRow row) : QuestAction
    {
        readonly QuestPlace _at = row.Place;
        /// <summary>The house that it lights, or null for a row that makes the windows dark.</summary>
        internal QuestPlace? Lit => _on ? _at : null;
        readonly bool _on = row.Details is "on" or "off" ? row.Details == "on" : throw new FormatException($"'{row.Details}' is no light: write on or off");
        public override void Begin(Story story) => Game(story).SetLights(_at, _on);
    }

    /// <summary>details: "in" or "out", and in how many seconds, or at once.</summary>
    sealed class Fade : QuestAction
    {
        readonly bool _out;
        readonly float _seconds;
        public Fade(QuestRow row)
        {
            (var word, _seconds) = Timed(row.Details, 0);
            _out = word is "in" or "out" ? word == "out" : throw new FormatException($"'{row.Details}' is no fade: write in or out, and the seconds, such as in 2");
        }
        public override void Begin(Story story) => Game(story).Darken(_out ? 1 : 0, _seconds);
        public override bool Step(Story story, float seconds) => !Game(story).Darkens;
    }

    /// <summary>The camera, apart from the car. details: a place, close for the house at the place of the row without the car before it, or car for the view of the driver. With seconds, as in "car, in 3", or "in 3" for the place of the row, it goes there from where it is.</summary>
    sealed class Look : QuestAction
    {
        readonly QuestPlace? _at;
        readonly float _seconds;
        readonly bool _over;
        public Look(QuestRow row)
        {
            (var word, _seconds) = Timed((row.Details.StartsWith("in ") ? row.Place?.Name + ", " + row.Details : row.Details).Replace(", in ", " "), 0);
            _at = word == "car" ? null : word == "" ? row.Place : word == "close" ? row.Place : row.Find(word);
            _over = word == "close";
        }
        public override void Begin(Story story) => Game(story).LookAt(_at, _seconds, _over);
        public override bool Step(Story story, float seconds) => Game(story).LooksThere;
    }

    /// <summary>Puts the player in a car, on the road in front of the place. details: a file of cars/ without its ending, or nothing for the car that they have.</summary>
    sealed class Car : QuestAction
    {
        readonly string _name;
        readonly QuestPlace _at;
        public override QuestPlace? CarAt => _at;
        public Car(QuestRow row)
        {
            var known = CityFiles.Cars().Select(Path.GetFileNameWithoutExtension).ToArray();
            (_name, _at) = (row.Details, row.Place);
            if (_name != "" && !known.Contains(_name)) throw new FormatException($"there is no car '{_name}': write {string.Join(", ", known)}");
        }
        public override void Begin(Story story) => Game(story).Seat(_name, _at.Stop);
        public override bool Step(Story story, float seconds) => !Game(story).Jumps;
    }
}
