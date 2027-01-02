using Microsoft.Xna.Framework;
using Stories;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>What the quests of quests/ do with the game, see SceneActions. Each gives back what it changed when the quest ends or is left.</summary>
public sealed partial class CityGame
{
    const float ComesBack = 1.5f;            // seconds until the picture is there again after a quest that ended in the dark
    float _dark, _darkTo, _darkIn;           // 0 to 1, where it goes to, and how much in a second
    DarkCover _darkCover = null!;            // what draws it
    string? _weather;                        // of a quest
    bool _noTraffic;
    float _drove;                            // seconds of this drive that the car was moving
    bool _off;                               // a car that a quest puts down stands there with its engine and lamps off until the player drives
    const float Learned = 6;                 // of them, and the keys of a drive aren't shown any more
    int _keptAt;                             // Story.Changes when the finished quests were last looked at
    string _kept = "";                       // the finished quests of quests/, as they are in the file of KeptSettings
    QuestPlace? _look;
    bool _lookOver;
    (Vector3 Eye, Vector3 Target)? _lookFrom;
    float _looked, _lookFor;

    /// <summary>What the window of Esc offers: every quest, but none in Free Mode, and to leave the one that plays.</summary>
    ((string Title, Action Do)[] All, (string Title, Action Do)? Leave, string? But) StoriesNow() => _story == null || _justDriving ? ([], null, null) :
        (_story.Book.InOrder.Where(q => !_story.Hides(q)).Select(q => (q.Quest.Title, (Action)(() => PlayQuest(q)))).ToArray(),
        _story.Playing is { } now ? ($"Leave the story: {now.Quest.Title}", _story.Leave) : null, Together ? "Only when you play alone" : null);

    /// <summary>A plain start by a player opens on the title screen. Every argument asks for something else: a run, a test, a game with others, a game without a window.</summary>
    internal static bool OpensOnTitle(string[] args) => args.Length == 0;

    /// <summary>Free Mode: no quest begins and nobody talks. The shops and the bed are there.</summary>
    bool _justDriving;
    internal bool JustDriving => _justDriving;
    /// <summary>Story Mode was chosen on the title screen: it has its own money, mods and looks, and a repair is paid. A game that began without the title screen has those of Free Mode.</summary>
    bool _storyMode;
    internal bool InStoryMode => _storyMode;

    /// <summary>Story Mode of the title screen: the story goes on with the first quest that wasn't played to its end. When those that begin from here are all over, the player is at home, where the others wait;
    /// without a home the story begins again.</summary>
    internal void StoryMode()
    {
        JustDrive(false);
        ForMode(true);
        _story.Leave();
        ShowCars(false);
        LeavePlane();                                                         // no G in the story, so no way out of it
        if (_driven != _first) Change(_first);                                // chosen in Free Mode: nothing in the story could bring the player's own car back
        var quests = _story.Book.InOrder.Where(q => !_story.Hides(q)).ToArray();
        if (quests.FirstOrDefault(q => _story.State(q.Quest.Name) != QuestState.Done) is { } next) PlayQuest(next);
        else if (_story.Waiting.FirstOrDefault(s => s.Parks != null) is { Parks: { } home }) BeginJump(Jump(home));
        else if (quests.Length > 0) PlayQuest(quests[0]);
    }

    /// <summary>Free Mode of the title screen: the same city without quests and talks.</summary>
    internal void FreeMode()
    {
        JustDrive(true);
        ForMode(false);
    }

    /// <summary>The money of this mode and what it has bought: nothing of the one is there in the other.</summary>
    void ForMode(bool story)
    {
        if (story == _storyMode) return;
        _storyMode = story;
        TakePurse();
        Recolor();
        TellPaint();
        TellLoad();
    }

    void JustDrive(bool only)
    {
        Session?.Note($"mode {(only ? "free" : "story")}");
        if (only == _justDriving) return;
        _justDriving = only;
        NewStory();
    }

    /// <summary>The row Title screen of the window of Esc: the car is back where the game starts, as after Restart, and the title screen asks again.</summary>
    internal void ToTitle()
    {
        if (EventOff(Online.Held.Restart)) return;
        BeginAgain();
        _pause.ShowTitle();
    }

    /// <summary>from: a point of it to begin at, for trying it. Nothing: from its first row.</summary>
    internal void PlayQuest(PlayedQuest quest, string? from = null)
    {
        if (Together) return;
        LeaveShop();
        ShowCars(false);
        _storyView.List(false);
        _free = _worldMap.Open = _hazePanel.Open = _cloudPanel.Open = false;
        (_earned, _repaired) = (0, 0);
        (Destination, _toRoad) = (null, null);                                // the line on the map leads where the quest does
        _story.Play(quest, from);
    }

    /// <summary>A quest that waits could begin: a page says what it is, what it pays and what it needs, and asks. One that refuses says why instead.</summary>
    internal void Offer(PlayedQuest quest)
    {
        if (Together)
        {
            if (_story.Book.Spots.Exists(s => s.Plays == quest.Quest.Name)) Notify("Only when you play alone");
            return;
        }
        bool refuses = _story.Refuses(quest);
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        var lines = refuses ? [] : OfferLines(quest);
        Session?.Note(FormattableString.Invariant($"quest offered={quest.Quest.Name} damage={DamagePercent} refuses={(refuses ? 1 : 0)} ms={System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds:F0}"));
        if (refuses) { PlayQuest(quest); return; }
        _pause.Ask(quest.Quest.Title, lines, [("Accept", () => PlayQuest(quest))], () =>
        {
            Session?.Note($"quest declined={quest.Quest.Name}");
            _story.Decline(quest);
        }, "Not now");
    }

    List<string> OfferLines(PlayedQuest quest)
    {
        var lines = new List<string>();
        if (quest.Said.FirstOrDefault(s => s.Speaker != "") is { Speaker: { } who }) lines.Add($"From {who}");
        if (quest.Quest.Steps is [var first, ..]) lines.Add(first.Text);
        if (_story.PaysOf(quest).Sum(p => p.Yen) is > 0 and var yen) lines.Add($"Pays {Stories.Story.Money(yen)}");
        if (quest.Rows.Select(r => r.Action).OfType<QuestActions.Refuse>().SelectMany(r => r.Terms.States).Where(s => s is { What: "damage", Over: not null }).Select(s => s.Over!.Value).DefaultIfEmpty(101).Min() is < 100 and var most)
            lines.Add(FormattableString.Invariant($"Needs a car with less than {MathF.Ceiling(most):0} % damage"));
        lines.Add("Not now? Stop here again when you want it.");
        return lines;
    }

    long _earned, _repaired;                                                    // in the quest that plays

    /// <summary>A quest is over: for some seconds the screen says what came of it, while the player drives on.</summary>
    void WrapUp(PlayedQuest quest)
    {
        _storyView.WrapUp(quest.Quest.Title, _earned, _repaired, _purse.Money);
        (_earned, _repaired) = (0, 0);
    }

    /// <summary>While the rows above a point are passed over: a fade and a move of the camera are over at once. True: no car is on its way to where a row puts it.</summary>
    bool HurryQuest()
    {
        (_dark, _looked) = (_darkTo, _lookFor);
        return _jump == null;
    }

    /// <summary>A drive that is passed over: the car stands where it led, with its engine on, and the picture is there as on every drive.</summary>
    internal void CarryTo(Flat stop)
    {
        BeginJump(Jump(stop));
        ArriveLater();
        TurnOff(false);
        if (_darkTo > 0) Darken(0, 0);
    }

    /// <summary>In every frame, but not in a pause.</summary>
    internal void StepQuest(float seconds)
    {
        float step = Math.Min(seconds, 1 / 15f);                              // after a long frame it goes on from where it was
        if (_dark != _darkTo) _dark = _darkTo > _dark ? Math.Min(_dark + _darkIn * step, _darkTo) : Math.Max(_dark - _darkIn * step, _darkTo);
        if (_looked < _lookFor) _looked = Math.Min(_looked + step, _lookFor);
        _story.Step(step);
        if (_questShop && _story.Doing is not SceneActions.Repair) LeaveShop();  // H began its point again
        if (_story.Changes != _keptAt && (_keptAt = _story.Changes) > 0 && _story.Book.Played.Count > 0 && string.Join(' ', _story.Finished) is var done && done != _kept) KeptSettings.Write(_settings, "finished", _kept = done);
        if (_off && _story.Doing is { Drives: true }) TurnOff(false);
        StepLater();
        _drove = _story.Doing is { Drives: true } ? _drove + (MathF.Abs(_car.State.Speed) > 1 ? step : 0) : 0;
        if (_darkTo > 0 && _story.Doing is { Drives: true }) Darken(0, ComesBack);          // nobody drives in the dark
        if (!_story.Stages && !_showsPlace) (_look, _lookFrom) = (null, null);
    }

    /// <summary>For when the player has to drive a part again: the weather, the clock and the streets as they are now.</summary>
    Action KeepWorld()
    {
        var (weather, hour) = (Weather, _day.Hour);
        return () =>
        {
            ThingsBack();
            Restore(weather);
            _day.Set(hour);
        };
    }

    /// <summary>For the sheet of a quest: why the car isn't at the place that the quest leads to, though it stands there.</summary>
    internal string WhyNotThere() => _story.DrivesTo is { } spot ? _circles.WhyNot(spot, _car.State.InWorld, _car.State.Height) : "no quest leads anywhere";

    /// <summary>The line on the map to where the quest leads, once it is there.</summary>
    internal Flat[]? WayOfQuest() => _route is { Leads: true } line && line.Goal == Goal ? [.. line.Points] : null;

    // ------------------------------------------------------------ the dark
    internal float Dark => _dark;
    internal bool Darkens => _dark != _darkTo;
    internal void Darken(float to, float seconds)
    {
        _story.Undo("fade", () => (_darkTo, _darkIn) = (0, 1 / ComesBack));
        (_darkTo, _darkIn) = (to, seconds > 0 ? 1 / seconds : 0);
        if (seconds <= 0) _dark = to;
    }

    // ------------------------------------------------------------ weather, clock and traffic
    internal void SetWeather(string name)
    {
        var before = Weather;
        _story.Undo("weather", () => { _weather = null; Restore(before); });
        _weather = name;
        Sky.Set(_cloudPlan!.Under(name));
        Blow();
        BeginRain();
    }

    internal void HoldHour(double hour, bool stays, double? atArrival = null)
    {
        double before = _day.Hour;
        _story.Undo("hour", () => _day.Set(before), stays);
        _story.Undo("clock", () => { _day.Stands = false; _later = null; });
        _day.Stands = true;
        _day.Set(hour);
        _later = atArrival is { } to ? (hour, to, 0, 0, false) : null;
    }

    /// <summary>The hour that gets later along the next drive of the quest: at its start and at its end, the longest way that was left, the largest share of it that is driven, and whether that drive has begun.</summary>
    (double From, double To, float Far, float Share, bool Drives)? _later;

    /// <summary>The share of a way that is driven, when so much of it is left. It never gets smaller: a detour doesn't turn the clock back.</summary>
    internal static float ShareDriven(float left, float far, float before) => far <= 0 ? before : Math.Clamp(Math.Max(before, 1 - left / far), 0, 1);

    /// <summary>The clock follows the way and not the time, so that a quick driver and a slow one arrive in the same light.</summary>
    void StepLater()
    {
        if (_later is not var (from, to, far, share, drives)) return;
        if (_story.Doing is { Drives: true } && Goal is { } goal)
        {
            float left = WayLeft(goal);
            far = Math.Max(far, left);
            share = ShareDriven(left, far, share);
            _later = (from, to, far, share, true);
            _day.Set(from + (to - from) * share);
        }
        else if (drives) ArriveLater();
    }

    /// <summary>How far it is to the goal of the drive, in m: along the line on the map when it leads there, or else straight. Null: no quest has the player drive now.</summary>
    internal float? LeftOfDrive => _story.Doing is { Drives: true } && Goal is { } goal ? WayLeft(goal) : null;
    float WayLeft(Flat goal) => _route is { Leads: true } line && line.Goal == goal ? line.Left : Flat.Distance(_car.State.InWorld, goal);

    /// <summary>For a drive that nobody sees: the line on the map follows the car as it does in every picture of the game, and the hour with it.</summary>
    internal void FollowWay() => _route?.Follow(Leads, _car.State.InWorld, _car.State.Height, _car.State.Heading, true);

    Traffic.Route? _measures;                                                           // for the ways that a quest pays by
    readonly Dictionary<(QuestPlace, QuestPlace), float> _meters = [];

    /// <summary>The way from one place of a quest to another, as a car drives that stands before the first one on its side of the road.</summary>
    float Meters(QuestPlace from, QuestPlace to)
    {
        if (_meters.TryGetValue((from, to), out float known)) return known;
        return _meters[(from, to)] = (_measures ??= new Traffic.Route(_roadMap)).Meters(from.Stop, from.Front, to.Stop);
    }

    void ArriveLater()
    {
        if (_later is not { } later) return;
        _day.Set(later.To);
        _later = null;
    }

    /// <summary>The houses whose windows a quest lights, among others that it keeps dark. Two at most: another one takes the place of the first.</summary>
    readonly List<Flat> _litHouses = [];
    Flat? _darkAt;

    /// <summary>For tests: the lit houses, or nothing when the windows are as ever.</summary>
    internal string Lights => _darkAt == null ? "as ever" : $"{_litHouses.Count} lit";

    internal void SetLights(QuestPlace at, bool on)
    {
        const float far = 80;
        _story.Undo("lights", () => { _litHouses.Clear(); _darkAt = null; if (_nightLights != null) _nightLights.Quest = (default, 0, []); });
        Flat house = PlaceFacts.House(Region, at)?.At ?? at.Front;             // where the model of the house stands: a wide one is farther from the place than the picture looks for it
        _litHouses.Remove(house);
        if (on) _litHouses.Add(house);
        if (_litHouses.Count > 2) _litHouses.RemoveAt(0);
        if (!on || _darkAt == null) _darkAt = at.Front;
        if (_nightLights != null) _nightLights.Quest = (_darkAt.Value, far, _litHouses);
    }

    internal void SetTraffic(bool normal)
    {
        _story.Undo("traffic", () => Empty(false));
        Empty(!normal);
    }

    void Empty(bool streets)
    {
        if (_noTraffic == streets) return;
        _noTraffic = streets;
        EmptyStreets();
    }

    void EmptyStreets()
    {
        if (_traffic == null || _traffic.None == _noTraffic) return;
        _traffic.None = _noTraffic;
        Session?.Note($"streets empty={(_noTraffic ? 1 : 0)}");
    }

    // ------------------------------------------------------------ the camera
    /// <summary>A quest shows something from there, and not from behind the car.</summary>
    bool Watches => _look != null || _looked < _lookFor;
    internal bool HidesCar => _look != null && _lookOver || Flies;
    /// <summary>For tests: the car is drawn where it stands.</summary>
    internal bool ShowsCar => _scene.Cars[_driven].Body.Places[0].Place.Z > -1000;
    /// <summary>The camera stands where it should, and all that it sees is there.</summary>
    internal bool LooksThere => _looked >= _lookFor && (_look == null || _surroundings!.Comes(new(_look.Eye, 0)));

    /// <summary>over: over the car before the place. It is hidden until the camera goes on: it stands where the box of a talk is, so nobody sees it come when the box goes.</summary>
    internal void LookAt(QuestPlace? place, float seconds, bool over = false)
    {
        _lookFrom = seconds > 0 ? View() : null;
        _lookOver = over;
        if (place != null && !over) place = StoryPlaces.Framed(place, LookHigh, LookTo, _car.State.InWorld, _car.State.Heading, _car.Values.Length, _car.Values.Width, _car.Values.RoofHeight, CameraAim.Lens, (float)WindowSize.Y / WindowSize.X, StoryView.TalkCovers);
        (_look, _looked, _lookFor) = (place, 0, seconds);
    }
    const float LookHigh = 2.2f, LookTo = .6f;                                  // m over the road: the eye of a look at a place, and what it looks at

    /// <summary>For the sheet of a quest: the camera looks at a place, and the box of a talk would cut the car there.</summary>
    internal bool BoxCutsCar => _look is { } at && !_lookOver && StoryPlaces.Sees(new(at.Eye, LookHigh), new(at.Front, LookTo), _car.State.InWorld, _car.State.Heading, _car.Values.Length, _car.Values.Width, _car.Values.RoofHeight,
        CameraAim.Lens, (float)WindowSize.Y / WindowSize.X, StoryView.TalkCovers) == StoryPlaces.Shows.Cut;

    /// <summary>For the sheet of places (citycli talk --places): the camera stands where "look" puts it for this place, without a quest, until it gets null.</summary>
    internal void ShowPlace(QuestPlace? place)
    {
        _showsPlace = place != null;
        LookAt(place, 0);
    }
    bool _showsPlace;

    /// <summary>For the sheet of a quest: how far from the car the closest part lies that a car has lost, in m.</summary>
    internal float LostNear => _lost?.Nearest ?? float.PositiveInfinity;

    /// <summary>For the sheet of a quest: the player as if they had typed this name, or "" for one who never did.</summary>
    internal void Name(string name) => ((ITogether)this).Typed[PauseMenu.Name] = name;

    internal void AskName(Action done) => _pause.AskName(() =>
    {
        KeptSettings.Write(_settings, "name", Typed(PauseMenu.Name));
        done();
    });

    /// <summary>How far the camera is on its way to another place, 1 when it isn't on one.</summary>
    internal float Panned => _lookFrom == null || _looked >= _lookFor ? 1 : _looked / _lookFor;

    internal (Vector3 Eye, Vector3 Target) View()
    {
        var (eye, target, _) = Follow();
        if (_look is { } at)
        {
            Vector3 Over(Flat p, float ground, float high) => new(p.X - _origin.X, p.Y - _origin.Y, ground + high);
            float road = _world.StreetAt(at.Stop);
            var (up, to) = _lookOver ? StoryPlaces.OverCar(at, _car.Values.Length, _car.Values.Width, _car.Values.RoofHeight, CameraAim.Lens * WindowSize.Y / WindowSize.X * (1 - 2 * StoryView.TalkCovers)) : (LookHigh, LookTo);
            (eye, target) = (Over(at.Eye, road, up), Over(at.Front, road, to));
        }
        if (_lookFrom is not { } from || _looked >= _lookFor) return (eye, target);
        float share = _looked / _lookFor;
        share = share * share * (3 - 2 * share);
        return (Vector3.Lerp(from.Eye, eye, share), Vector3.Lerp(from.Target, target, share));
    }

    // ------------------------------------------------------------ the car
    internal bool Off => _off;
    void TurnOff(bool off)
    {
        _off = _effects.Off = off;
        if (_nightLights != null) _nightLights.CarOff = off;
    }

    internal bool Jumps => _jump != null;

    /// <summary>name: of a car, or "" for the one that is driven. It is whole, and its tank is full.</summary>
    internal void Seat(string name, Flat stop)
    {
        int before = _driven;
        _story.Undo("car", () =>
        {
            _jump = null;
            TurnOff(false);
            if (_driven == before) return;
            Repair();
            Change(before);
        });
        _look = null;
        int to = name == "" ? _driven : _cars.FindIndex(c => c.File == $"cars/{name}.txt");
        BeginJump(Way());

        IEnumerable<(Flat Position, float Heading, float? Height)?> Way()
        {
            foreach (var place in Jump(stop))
            {
                if (place != null)
                {
                    while (Cover < 1) yield return null;                    // nobody sees the other car come
                    if (to != _driven)
                    {
                        Take(to);
                        Session?.Uses("car", CarTexts);
                    }
                    Repair();
                    FillTank();
                    TurnOff(true);
                }
                yield return place;
            }
        }
    }
}
