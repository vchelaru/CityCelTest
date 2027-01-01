using System.Globalization;
using System.Numerics;

namespace Stories;

public static partial class QuestActions
{
    /// <summary>
    /// Somebody says a line while the player drives: it shows in the small box at the top, which doesn't take the keys and goes away by itself. The row stands above the drive, in the same point, as a failure does.
    /// who: the speaker. details: "after 20: Nice evening, isn't it?", seconds of this drive, or "passing bridge: We're halfway.", when the car is near that place, at any speed.
    /// Once for each time that the point begins. A line waits while something else is said, and is left out when the drive ends before it.
    /// </summary>
    public sealed class OnTheWay : QuestBeside
    {
        /// <summary>The longest line, in letters: it is read at a glance, while driving.</summary>
        public const int Longest = 70;
        /// <summary>So near a place the car passes it, in m.</summary>
        public const float Near = 40;
        /// <summary>For those who write one.</summary>
        public const string How = "write 'after <seconds>: <what is said>' or 'passing <place>: <what is said>'";

        readonly Talk _talk;
        /// <summary>Seconds of the drive, or null for a place.</summary>
        public readonly float? After;
        public readonly QuestPlace? Passing;
        public readonly (string Speaker, string Mood) Face;
        float _driven;
        bool _told;

        public OnTheWay(QuestRow row)
        {
            var (when, line) = row.Details.Split(':', 2, StringSplitOptions.TrimEntries) is [var a, var b] ? (a, b) : throw new FormatException($"'{row.Details}' doesn't say when: {How}");
            if (when.Split(' ', StringSplitOptions.RemoveEmptyEntries) is not [var word, var what] || word is not ("after" or "passing")) throw new FormatException($"'{when}' is no moment of a drive: {How}");
            if (word == "passing") Passing = row.Find(what);
            else After = float.TryParse(what, CultureInfo.InvariantCulture, out float s) && s is >= 0 and <= 3600 ? s : throw new FormatException($"'{what}' is no number of seconds: {How}");
            var said = new Say(row with { Details = Short(line, Longest, "what is said on the way") });
            Face = said.Face;
            _talk = new("", true) { Lines = [new Stories.Say(Face.Speaker, line, [], Face.Mood)] };
        }

        public override void Begin(Story story) => (_driven, _told) = (0, false);

        public override void Driving(Story story, float seconds)
        {
            _driven += seconds;
            if (_told || story.Talk != null || (Passing is { } place ? Vector2.Distance(place.Stop, story.Car) > Near : _driven < After)) return;
            _told = true;
            story.Tell(_talk);
        }
    }
}
