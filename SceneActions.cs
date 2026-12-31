using System.Globalization;
using Daylight;
using Stories;

namespace CityCelTest;

/// <summary>What the game does in a quest of quests/: the words of the column action that aren't in QuestActions, and a class for each.</summary>
public static class SceneActions
{
    static readonly (string Word, Func<QuestRow, QuestAction> Make)[] Kinds =
        [("weather", r => new Weather(r)), ("hour", r => new Hour(r)), ("traffic", r => new Traffic(r)), ("fade", r => new Fade(r)), ("look", r => new Look(r)), ("car", r => new Car(r))];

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

    /// <summary>details: "23:30". The clock stands still there.</summary>
    sealed class Hour(QuestRow row) : QuestAction
    {
        // spreadsheet programs like to add the seconds
        readonly double _hour = Day.Clock(row.Details) ?? (TimeOnly.TryParseExact(row.Details, "H:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var t) ? t.ToTimeSpan().TotalHours : throw new FormatException($"'{row.Details}' is no time: write it as 23:30"));
        public override void Begin(Story story) => Game(story).HoldHour(_hour);
    }

    /// <summary>details: none or normal.</summary>
    sealed class Traffic(QuestRow row) : QuestAction
    {
        readonly bool _none = row.Details is "none" or "normal" ? row.Details == "none" : throw new FormatException($"'{row.Details}' is no traffic: write none or normal");
        public override void Begin(Story story) => Game(story).SetTraffic(!_none);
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

    /// <summary>The camera, apart from the car. details: a place, or car for the view of the driver. With seconds, as in "car 3", it goes there from where it is.</summary>
    sealed class Look : QuestAction
    {
        readonly QuestPlace? _at;
        readonly float _seconds;
        public Look(QuestRow row)
        {
            (var word, _seconds) = Timed(row.Details.Replace(", in ", " "), 0);
            _at = word == "car" ? null : word == "" ? row.Place : row.Find(word);
        }
        public override void Begin(Story story) => Game(story).LookAt(_at, _seconds);
        public override bool Step(Story story, float seconds) => Game(story).LooksThere;
    }

    /// <summary>Puts the player in a car, on the road in front of the place. details: a file of cars/ without its ending, or nothing for the car that they have.</summary>
    sealed class Car : QuestAction
    {
        readonly string _name;
        readonly QuestPlace _at;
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
