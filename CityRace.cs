using CityGen;
using Microsoft.Xna.Framework.Input;
using Online;
using Traffic;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>
/// The host makes up a race in the window of Esc: the map asks where it starts and where it ends, each on the closest road, and a page asks whether to start it. Esc or B goes one step back
/// each time. The race itself is an event like the demolition derby, see Online.Race and CityEvent: this is only how its places are chosen. What every event shares stays there.
/// </summary>
public sealed partial class CityGame
{
    enum RaceStep { Start, End, Way, Sure }

    sealed class RaceSetup
    {
        public RaceStep Step;
        public IEnumerator<(Place Spot, Place[] Lanes, string Name)?>? Finds;     // looks for the road closest to what was chosen
        public Place Start;
        public Place[] Lanes = [];                                       // around the start, for the grid
        public Flat End;
        public string From = "", To = "";
        public Route? Way;                                               // from the start to the end, as the line will lead
        public double Since;
        public Place[] Grid = [];
        public float Meters;
    }

    const float NoRoad = 150;                                            // m from what was chosen to the closest lane, and there is no road near
    const float GridReach = 120;                                         // m around the start in which the lanes for the grid are
    const double WayTakes = 12;                                          // s until no way from the start to the end is found
    RaceSetup? _raceSetup;
    RoadMap? _roadMap;

    /// <summary>For tests: the step of making up a race, and what the map asks.</summary>
    internal string RaceShown => _raceSetup is { } s ? $"{s.Step}{(s.Finds != null ? " looks" : "")}, asks {_worldMap.Asks}, flags {string.Join(' ', _worldMap.Flags.Select(f => f.Name))}, keys {_worldMap.Keys}" : "none";
    /// <summary>For tests: where the race that is made up starts and ends, and its grid.</summary>
    internal (Place Start, Flat End, Place[] Grid)? RaceMade => _raceSetup is { Step: RaceStep.Sure } s ? (s.Grid[0], s.End, s.Grid) : null;

    /// <summary>What the window of Esc offers about events: the host or somebody alone makes up a race, or stops the event that runs. A guest reads why not.</summary>
    (string Title, Action Do, string? But)[] EventRows()
    {
        if (_round is { } r) return KeepsRound && r.Stage != Online.Stage.Over ? [($"Stop the {r.Of.Name.ToLowerInvariant()}", StopRound, null)] : [];
        return [("Create a race", BeginRaceSetup, !KeepsRound ? "Only the host can" : _story?.Playing != null ? "Not during a story" : null)];
    }

    void BeginRaceSetup()
    {
        if (!KeepsRound || _round != null || _story.Playing != null) return;
        _raceSetup = new();
        _free = false;
        if (!_worldMap.Open) _worldMap.Toggle(ButtonsLast);
        Session?.Note("race setup step=Start");
        AskForRace();
    }

    void EndRaceSetup()
    {
        if (_raceSetup == null) return;
        _raceSetup = null;
        (_worldMap.Asks, _worldMap.Open) = (null, false);
        _worldMap.Flags.Clear();
        Session?.Note("race setup step=none");
    }

    /// <summary>The map says what is asked now, and shows what was chosen before.</summary>
    void AskForRace()
    {
        var s = _raceSetup!;
        _worldMap.Asks = s.Step switch { RaceStep.Start => "Where does the race start?", RaceStep.End => "Where does it end?", RaceStep.Way => "Looking for the way", _ => null };
        _worldMap.Flags.Clear();
        if (s.Step > RaceStep.Start) _worldMap.Flags.Add((s.Start.At, "Start"));
        if (s.Step > RaceStep.End) _worldMap.Flags.Add((s.End, "End"));
    }

    void RaceTo(RaceStep step)
    {
        var s = _raceSetup!;
        (s.Step, s.Finds) = (step, null);
        if (step < RaceStep.Way) s.Way = null;
        Session?.Note($"race setup step={step}");
        AskForRace();
    }

    /// <summary>Esc or B while the map asks: one step back, and from the first one back to the window of Esc. True: the key was for this.</summary>
    bool RaceKeys(KeyboardState keys, KeyboardState last)
    {
        if (_raceSetup == null || _pause.Open || !IsActive) return false;
        bool Pressed(Keys k) => keys.IsKeyDown(k) && last.IsKeyUp(k);
        if (!Pressed(Keys.Escape) && !Pressed(Keys.Back) && !_push.B) return false;
        RaceBack();
        return true;
    }

    void RaceBack()
    {
        var s = _raceSetup!;
        if (s.Step == RaceStep.Start)
        {
            EndRaceSetup();
            _pause.Show(true);
        }
        else RaceTo(s.Step == RaceStep.End ? RaceStep.Start : RaceStep.End);
    }

    /// <summary>One frame of the map that asks: a click or A chooses the place.</summary>
    void PickForRace(KeyboardState keys, MouseState mouse, MouseState lastMouse, GamePadState pad, GamePadState lastPad, float seconds)
    {
        var s = _raceSetup!;
        _worldMap.Look(_source, _around, WindowSize, _car.State.InWorld);
        if (_worldMap.Hand.Step(keys, mouse, lastMouse, pad, lastPad, _car.Handling.DeadZone, _worldMap.Targets, _car.State.InWorld, seconds) is not { } at) return;
        if (s.Step > RaceStep.End || s.Finds != null || _worldMap.Hand is { Fast: true, Pad: false }) return;       // the second click of a double click chooses nothing more
        PickRace(_worldMap.Hand.Under(at, _worldMap.Targets)?.Place ?? _worldMap.Now.ToLand(at));
    }

    /// <summary>The place that was chosen on the map for the step that asks now. Also for the copies that play by themselves, which have no mouse.</summary>
    void PickRace(Flat place)
    {
        var s = _raceSetup!;
        Session?.Note(FormattableString.Invariant($"race pick step={s.Step} at={place.X:F1},{place.Y:F1}"));
        s.Finds = RacePlace(place).GetEnumerator();
    }

    /// <summary>The closest place in a lane, the lanes around it, and what the place is called. Null in every turn until it is found; without a name: no road is near.</summary>
    IEnumerable<(Place Spot, Place[] Lanes, string Name)?> RacePlace(Flat land)
    {
        foreach (var found in SpotsIn(land))
        {
            if (found is not var (spots, region)) { yield return null; continue; }
            int best = -1;
            for (int i = 0; i < spots.Length; i++) if (!spots[i].Start && (best < 0 || spots[i].Far < spots[best].Far)) best = i;
            if (best < 0 || spots[best].Far > NoRoad * NoRoad) { yield return (default, [], ""); continue; }
            var at = spots[best].Spot.Position;
            var lanes = spots.Where(p => !p.Start && Flat.DistanceSquared(p.Spot.Position, at) < GridReach * GridReach).Select(p => new Place(p.Spot.Position, p.Spot.Heading)).ToArray();
            yield return (new(at, spots[best].Spot.Heading), lanes, NameAt(region, at));
        }
    }

    /// <summary>The street and the town there, as the map names them.</summary>
    internal static string NameAt(Region region, Flat at)
    {
        string town = TownAt(region.Plan, at), street = "";
        float least = 8;                                                // m beside it
        foreach (var s in MapStreet.In(region))
            foreach (var p in s.Points)
                if (Flat.Distance(p, at) - s.Half - MapStreet.Apart / 2 is var far && far < least && s.Name != "") (least, street) = (far, s.Name);
        return street == "" ? town == "" ? "the open road" : town : town == "" ? street : $"{street}, {town}";
    }

    /// <summary>Every frame while a race is made up.</summary>
    void StepRaceSetup()
    {
        if (_raceSetup is not { } s) return;
        if (!KeepsRound || _round != null || _loading != null || !_worldMap.Open) { EndRaceSetup(); return; }
        if (s.Finds != null)
        {
            s.Finds.MoveNext();
            if (s.Finds.Current is not { } found) return;
            s.Finds = null;
            Picked(s, found);
        }
        if (s.Step != RaceStep.Way) return;
        s.Way!.Follow(s.End, s.Start.At, null, s.Start.Heading);
        if (s.Way.Leads) WayFound(s);
        else if (_partyTime - s.Since > WayTakes) Refuse("No road leads from the start to the end", "no_way", RaceStep.End);
    }

    void Refuse(string says, string why, RaceStep back)
    {
        Notify(says, $"race refused why={why}");
        if (_raceSetup!.Step != back) RaceTo(back);
    }

    void Picked(RaceSetup s, (Place Spot, Place[] Lanes, string Name) found)
    {
        if (found.Name == "") { Refuse("No road is near that place", "no_road", s.Step); return; }
        if (s.Step == RaceStep.Start)
        {
            (s.Start, s.Lanes, s.From) = (found.Spot, found.Lanes, found.Name);
            RaceTo(RaceStep.End);
            return;
        }
        if (Flat.Distance(found.Spot.At, s.Start.At) < Race.Shortest) { Refuse($"The end must be at least {Race.Shortest:0} m from the start", "short", RaceStep.End); return; }
        (s.End, s.To, s.Way, s.Since) = (found.Spot.At, found.Name, new Route(_roadMap!, shortest: true, reach: EventReach), _partyTime);
        RaceTo(RaceStep.Way);
    }

    /// <summary>The way is there: the grid stands in the lanes at its beginning, along it, and the page asks whether to start.</summary>
    void WayFound(RaceSetup s)
    {
        var way = s.Way!.Points;
        var ahead = Flat.Normalize(way[1] - way[0]);
        // the lane that the way leaves in, which may be the other side of the road than the closest one
        Place first = new(s.Start.At, MathF.Atan2(ahead.Y, ahead.X));
        float least = 10;
        foreach (var lane in s.Lanes)
            if (MathF.Cos(lane.Heading) * ahead.X + MathF.Sin(lane.Heading) * ahead.Y > .8f && Flat.Distance(lane.At, way[0]) is var far && far < least) (least, first) = (far, lane);
        // for those who are in the game now; whoever joins before it begins gets a place as far as the road has room
        int there = _party?.There.Count() ?? 1;
        if (Race.Grid(s.Lanes, first, Party.Players, there) is not { } grid)
        {
            Refuse($"The road there has no room for {there} {(there == 1 ? "car" : "cars")}. Choose a start on a longer stretch", "no_room", RaceStep.Start);
            return;
        }
        (s.Grid, s.Meters) = (grid, s.Way.Left);
        RaceTo(RaceStep.Sure);
        Session?.Note(FormattableString.Invariant($"race made from={grid[0].At.X:F1},{grid[0].At.Y:F1} heading={grid[0].Heading:F2} to={s.End.X:F1},{s.End.Y:F1} meters={s.Meters:F0}"));
        _pause.Ask("Create a race", [$"From {s.From} to {s.To}, {DistanceText.Of(s.Meters)}.", "All players are put on the road at the start. The first at the end wins, by any way: the line shows the shortest."], [("Start", StartRace)], RaceBack);
    }

    void StartRace()
    {
        if (_raceSetup is not { Step: RaceStep.Sure } s) return;
        EndRaceSetup();
        if ((_party?.There.Count() ?? 1) > s.Grid.Length) Notify($"The road at the start has no room for {_party!.There.Count()} cars. Choose another start", "race refused why=no_room_now");
        else if (!BeginRound(TheRace, s.Grid, Race.Setup(s.End))) Notify("The race can't begin now", "race refused why=round");
    }
}
