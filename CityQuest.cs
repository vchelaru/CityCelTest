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
    string _keptPlayed = "", _keptSaid = ""; // Story.Played and Story.SaidOnce, as they are there
    QuestPlace? _look;
    bool _lookOver;
    (Vector3 Eye, Vector3 Target)? _lookFrom;
    float _looked, _lookFor;

    /// <summary>What the window of Esc offers: every quest, but none in Free Mode, and to leave the one that plays.</summary>
    ((string Title, Action Do)[] All, (string Title, Action Do)? Leave, string? But) StoriesNow() => _story == null || _justDriving ? ([], null, null) :
        (_story.Book.InOrder.Where(q => !_story.Hides(q)).Select(q => (q.Quest.Title, (Action)(() => PlayQuest(q)))).ToArray(),
        _story.Playing is { } now ? ($"Leave the story: {now.Quest.Title}", _story.Leave) : null, Together ? "Single player only" : null);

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

    /// <summary>The title screen has Continue and Restart in place of Story Mode: a quest was played to its end, a job was done or a line said once, or Story Mode's money or what it bought is kept.</summary>
    internal bool StoryBegun => _story.Finished.Any() || _story.Played.Any() || _story.SaidOnce.Any() || KeptSettings.HasStory(_settings);

    /// <summary>Restart of the title screen, after Yes: nothing of the story is kept, on this computer or here, and it begins at its first quest with the money of a new player and no paint or parts bought.
    /// The player's name, the settings and all of Free Mode stay.</summary>
    internal void RestartStory()
    {
        Session?.Note("story restart");
        KeptSettings.ForgetStory(_settings);
        if (!_justDriving) NewStory();                                        // or StoryMode makes the new one
        if (_storyMode)
        {
            TakePurse();
            Recolor();
            TellPaint();
            TellLoad();
        }
        StoryMode();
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
        _repaired = 0;
        (Destination, _toRoad) = (null, null);                                // the line on the map leads where the quest does
        _story.Play(quest, from);
    }

    /// <summary>A quest that waits could begin: a page says its title and its pay, and asks Yes or No. One that refuses says why instead, and one that opens "without asking" plays at once.</summary>
    internal void Offer(PlayedQuest quest)
    {
        if (Together)
        {
            if (_story.Book.Spots.Exists(s => s.Plays == quest.Quest.Name)) Notify("Single player only");
            return;
        }
        bool refuses = _story.Refuses(quest), asks = quest.Opens is not { WithoutAsking: true };
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        var lines = refuses || !asks ? [] : _story.Offers(quest);
        Session?.Note(FormattableString.Invariant($"quest offered={quest.Quest.Name} damage={DamagePercent} refuses={(refuses ? 1 : 0)} asks={(asks ? 1 : 0)} ms={System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds:F0}"));
        if (refuses || !asks) { PlayQuest(quest); return; }
        _pause.Ask(quest.Quest.Title, lines, [("Yes", () => PlayQuest(quest))], () =>
        {
            Session?.Note($"quest declined={quest.Quest.Name}");
            _story.Decline(quest);
        }, "No");
    }


    float _circlesIn;
    string _circlesTold = "";

    /// <summary>For a mark: the circle that the mouse points at, with what the story has there now. With a comma before it, or nothing.</summary>
    string AboutCircle(ZMark.Hit? hit) => hit != null && CirclesShown().Find(s => Flat.Distance(s.Place, new Flat(hit.At.X, hit.At.Y)) <= SpotFit.Radius(RegionAt(s.Place), s)) is { } spot
        ? $", circle of spot {spot.Name}{(spot.Action is { } action ? $" ({action})" : "")}, story: {_story.Circles()}" : "";

    long _repaired;                                                             // at the end of the quest that plays

    /// <summary>A quest is over: for some seconds the screen says what came of it, while the player drives on. Only the money of its end: what was paid before a drive was in the money plate then. Not after a job: the gain in the money plate is its only sign.</summary>
    void WrapUp(PlayedQuest quest)
    {
        bool shows = quest.Opens is not { EveryTime: true };
        Session?.Note(FormattableString.Invariant($"quest over={quest.Quest.Name} wrapup={(shows ? 1 : 0)} paid={_story.Gained} repairs={_repaired} money={_purse.Money}"));
        if (shows) _storyView.WrapUp(quest.Quest.Title, _story.Gained, _repaired);
        _repaired = 0;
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
        if (Session != null && (_circlesIn -= step) <= 0)                     // a line whenever a circle comes or goes, can be used or not, or a quest that waits here can begin or not
        {
            _circlesIn = 1;
            if (_story.Circles() is var circles && circles != _circlesTold) Session.Note($"circles {_circlesTold = circles}");
        }
        if (_questShop && _story.Doing is not SceneActions.Repair) LeaveShop();  // H began its point again
        if (_story.Changes != _keptAt && (_keptAt = _story.Changes) > 0 && _story.Book.Played.Count > 0)
        {
            if (string.Join(' ', _story.Finished) is var done && done != _kept) KeptSettings.Write(_settings, "finished", _kept = done);
            // how often each job was done and which rows "say once" were said, as the finished quests: lines "played tofu_job 12; pizza_job 3" and "said tofu_job 3fa9c1d2"
            if (string.Join(';', _story.Played) is var played && played != _keptPlayed) { _keptPlayed = played; CarsKept.Write(_settings, "played", _story.Played); }
            if (string.Join(';', _story.SaidOnce) is var said && said != _keptSaid) { _keptSaid = said; CarsKept.Write(_settings, "said", _story.SaidOnce); }
        }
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
        if (_changing == null) TakeWeather();
        var (before, was) = (Weather, _chased);
        // the story holds the sky at what the row says, and at what it was before when the row is taken back; the quest's end gives it back. The chaser takes it there, or it is there at once while nobody sees the picture
        _story.Undo("weather", () =>
        {
            _weather = null;
            if (Unseen) { Restore(before); (_chased, _skySet, _hazeSet) = (was, Sky.Now, Haze.Now); }
            _changing!.Story(was);
        });
        // a quest that is left from the window of Esc leaves nothing behind, and the sky is there at once as the hour and the car are
        _story.Undo("sky", () => { Restore(before); (_chased, _skySet, _hazeSet) = (was, Sky.Now, Haze.Now); }, true);
        _weather = name;
        _questHolds = true;
        _changing!.Story(Of(name));
        if (!Unseen) return;
        Blows(name);
        (_chased, _skySet, _hazeSet) = (Of(name), Sky.Now, Haze.Now);
    }

    void Blows(string weather)
    {
        Sky.Set(_cloudPlan!.Under(weather));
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
    internal void FollowWay() => _route?.Follow(Leads, _car.State.InWorld, _car.State.Height, _car.State.Heading, true, PaidWay);

    /// <summary>The quest leads along a delivery: the line on the map is the way that one is paid by.</summary>
    bool PaidWay => _story.Delivers && Leads == Goal;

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
