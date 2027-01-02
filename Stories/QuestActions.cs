namespace Stories;

/// <summary>What can happen in a quest without the rest of the game: the words of the column action, and a class for each.</summary>
public static partial class QuestActions
{
    public static readonly IReadOnlyDictionary<string, Func<QuestRow, QuestAction>> Kinds = new Dictionary<string, Func<QuestRow, QuestAction>>
    {
        ["start"] = r => new Start(r), ["say"] = r => new Say(r), ["wait"] = r => new Wait(r), ["say one of"] = r => new SayOneOf(r), ["say of the hour"] = r => new SayOfHour(r), ["customer"] = r => new Customer(r), ["drive"] = r => new Drive(r), ["pay"] = r => new Pay(r), ["carries"] = r => new Carry(r), ["on the way"] = r => new OnTheWay(r), ["end"] = r => new End(r),
        ["tip"] = r => new Tip(r), ["say in time one of"] = r => new SayInTime(r),
    };

    static string Short(string text, int most, string what) => text.Length is > 0 && text.Length <= most ? text : throw new FormatException(text == "" ? $"write {what} in the column details" : $"{what} has {text.Length} letters, and at most {most} fit");

    /// <summary>The first row. details: the title.</summary>
    internal sealed class Start(QuestRow row) : QuestAction
    {
        public override QuestPlace? CarAt => row.At;
        public readonly string Title = Short(row.Details, StoryParser.LongestTitle, "the title of the quest");
    }

    /// <summary>The last row: everything is as it was before the quest. details: another quest that begins then, by its file, or nothing.</summary>
    internal sealed class End(QuestRow row) : QuestAction
    {
        public readonly string Next = row.Details;
        public override void Begin(Story story) => story.Finish(Next);
    }

    /// <summary>who: "Dad" or "Dad (worried)", or nobody. That is the name on the box, and faces.txt says whose face it has when the file of the face is called otherwise. details: what they say.</summary>
    internal class Say : QuestAction
    {
        readonly Talk _talk;
        readonly bool _names;
        public readonly (string Speaker, string Mood) Face;

        public Say(QuestRow row)
        {
            var (speaker, mood) = row.Who.Split('(', 2, StringSplitOptions.TrimEntries) is [var name, var rest] ? (name, rest.EndsWith(')') ? rest[..^1].Trim() : "") : (row.Who, "");
            if (row.Who.Contains('(') && mood == "") throw new FormatException($"'{row.Who}': write who speaks as Dad, or with a mood as Dad (worried)");
            if (speaker.Length > StoryParser.LongestSpeaker) throw new FormatException($"the speaker's name has {speaker.Length} letters, and at most {StoryParser.LongestSpeaker} fit");
            if (row.Details == "") throw new FormatException("write what they say in the column details");
            Face = (speaker, mood);
            _names = row.Details.Contains(Story.PlayerName);
            _talk = new("", false) { Lines = [new Stories.Say(speaker, row.Details, [], mood)] };
        }

        bool _said;

        public override void Begin(Story story)
        {
            _said = !_names || story.Names();                                  // a line with the player's name waits until the game has it
            if (_said) story.Tell(_talk);
        }
        public override void Pass(Story story) { }
        public override bool Step(Story story, float seconds)
        {
            if (!_said) Begin(story);
            return _said && story.Talk != _talk;
        }
    }

    /// <summary>details: seconds.</summary>
    sealed class Wait(QuestRow row) : QuestAction
    {
        readonly float _seconds = QuestRow.Seconds(row.Details);
        float _left;
        public override void Begin(Story story) => _left = _seconds;
        public override void Pass(Story story) { }
        public override bool Step(Story story, float seconds) => (_left -= seconds) <= 0;
    }

    /// <summary>Until the car is at the place, slowly. details: what to do, for the player.</summary>
    internal sealed class Drive(QuestRow row) : QuestAction
    {
        public readonly string Text = Short(row.Details, StoryParser.LongestStep, "what the player has to do");
        public readonly Spot Spot = new(row.Place.Name, row.Place.Stop, 8, false, null) { OfStep = true };
        public override bool Drives => true;
        public override QuestPlace? CarAt => row.Place;
        public override void Begin(Story story) => story.Lead(this);
        public override void Pass(Story story) => story.Driven(this);
        public override bool Step(Story story, float seconds) => story.Arrived;
    }
}
