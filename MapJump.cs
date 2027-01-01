using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>
/// Puts the car somewhere else: a guest beside the host, or a run on the road closest to a place. The road is found and the land there is made beside the game, while the picture fades out.
/// Once the screen is covered and the land is there, the car stands there and the picture fades in. Until then the car and all keys but Escape wait, so that nothing else can move the car.
/// A wait of more than half a second says where the car goes, with dots that turn: in a browser, where nothing works beside the game, a far town takes many seconds.
/// Where the time went is one line of the recording, see JumpWatch.
/// </summary>
public sealed partial class CityGame
{
    const float Fade = .15f;                 // s, out and in again
    IEnumerator<(Flat Position, float Heading, float? Height)?>? _jump;
    /// <summary>How far the screen is covered, 0 to 1.</summary>
    internal float Cover { get; private set; }
    int _held;                               // frames that stay covered: the first ones of a new place take longer
    const float SignAfter = .5f;             // s of a jump without a word
    long _jumpTurn;                          // when the jump's work of the last frame began, and how many ms it took: for the turn of this one
    double _jumpWorked;
    JumpWatch? _watch;
    /// <summary>What the covered screen says in this frame. Null: nothing, as in a jump that is over soon.</summary>
    internal string? WaitSign { get; private set; }
    /// <summary>How often that was drawn.</summary>
    internal int WaitSigns { get; private set; }
    /// <summary>For tests: no jump arrives sooner, in seconds.</summary>
    internal double JumpAtLeast { get; set; }
    /// <summary>The line about the last jump that is over, see JumpWatch.</summary>
    internal string? JumpTold { get; private set; }

    /// <summary>How often the car was sent somewhere else.</summary>
    internal int Jumped { get; private set; }

    void BeginJump(IEnumerable<(Flat Position, float Heading, float? Height)?> way)
    {
        Jumped++;
        _held = 0;
        _watch = new();
        _jumpTurn = 0;
        long began = System.Diagnostics.Stopwatch.GetTimestamp();
        _jump = way.GetEnumerator();
        _jump.MoveNext();
        _watch.Frame(began);
    }

    /// <summary>In every frame. True: the car is on its way, and nothing else happens.</summary>
    bool GoOnJumping(float seconds)
    {
        float step = Math.Min(seconds, 1 / 30f);                              // after a long frame it goes on from where it was
        if (_jump == null)
        {
            if (_held > 0) { _held--; _watch?.Frame(System.Diagnostics.Stopwatch.GetTimestamp()); }
            else
            {
                if (_watch != null) Tell();
                Cover = Math.Max(Cover - step / Fade, 0);
            }
            return false;
        }
        Cover = Math.Min(Cover + step / Fade, 1);
        long began = System.Diagnostics.Stopwatch.GetTimestamp();
        // Where one thread does everything, as in a browser, a covered frame gives the work as long as a frame of the start does, see WebTurn: with one short step a frame a far town took 1200 frames
        double turn = WebTurn(_jumpTurn == 0 ? 0 : System.Diagnostics.Stopwatch.GetElapsedTime(_jumpTurn, began).TotalMilliseconds - _jumpWorked);
        _jumpTurn = began;
        if (_jump.Current == null)
            do _jump.MoveNext();
            while (_jump.Current == null && Cover == 1 && Beside.Alone && System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds < turn);
        else _watch!.Part = "fade";
        _jumpWorked = System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds;
        _watch!.Frame(began);
        if (Cover == 1 && _watch.Seconds > SignAfter) WaitSign = _watch.To == "" ? "Driving there" : $"Driving to {_watch.To}";
        if (_jump.Current is not { } place || Cover < 1 || _watch.Seconds < JumpAtLeast) return true;
        (_jump, _held, _watch.Part) = (null, 2, "shown");
        Arrive(place);
        return true;
    }

    /// <summary>The picture comes back: the jump is over, and the recording gets its line.</summary>
    void Tell()
    {
        JumpTold = _watch!.End();
        (_watch, WaitSign) = (null, null);
        Session?.Note(JumpTold);
        if (Web) Console.WriteLine(JumpTold);
    }

    /// <summary>Finds the road that is closest to this place, and gets the land there. Null in every turn until all is ready, and then where the car goes.</summary>
    IEnumerable<(Flat Position, float Heading, float? Height)?> Jump(Flat land)
    {
        foreach (var spots in Spots(land))
        {
            if (spots == null) { yield return null; continue; }
            var road = LaneSpots.First(spots, null, _car.Values).Position;
            while (!Comes(road)) yield return null;
            var (at, heading) = LaneSpots.First(spots, _world, _car.Values);
            yield return (at, heading, null);
        }
    }

    /// <summary>All places in lanes of the land there, and how far each is. Null in every turn until they are found.</summary>
    IEnumerable<((Flat Position, float Heading) Spot, bool Start, float Far)[]?> Spots(Flat land)
    {
        foreach (var found in SpotsIn(land)) yield return found?.Spots;
    }

    /// <summary>The same, with the region that they are in.</summary>
    IEnumerable<(((Flat Position, float Heading) Spot, bool Start, float Far)[] Spots, Region Region)?> SpotsIn(Flat land)
    {
        int closest = Enumerable.Range(0, _source.Regions.Count).MinBy(i => Surroundings.Distance(_source.Regions[i].Land, land));
        if (_watch != null) (_watch.To, _watch.Part) = (TownAt(_source.Regions[closest].Plan, land), "town");
        var built = _source.Ask(closest);
        while (!built.IsCompleted) { Beside.Step(); yield return null; }
        if (_watch != null) _watch.Part = "lanes";
        var finds = Beside.Do(LaneSpots.Around(built.GetAwaiter().GetResult().Region, _car.Values.Length, land));
        while (!finds.IsCompleted) { Beside.Step(); yield return null; }
        yield return (finds.GetAwaiter().GetResult()!, built.GetAwaiter().GetResult().Region);
    }

    const float InTown = 1200;               // m from the middle of a town: farther out the place has no name

    /// <summary>The town there, or "" in open land.</summary>
    static string TownAt(RegionPlan plan, Flat land) =>
        plan.Hubs.Where(h => Flat.Distance(new((float)h.X, (float)h.Y), land) < InTown).MinBy(h => Flat.Distance(new((float)h.X, (float)h.Y), land))?.Name ?? "";

    /// <summary>One short turn in each frame. True: the ground there is ready, and the roads of the traffic. In a browser the first step after a jump took 0.8 s for these.</summary>
    bool Comes(Flat at)
    {
        if (_watch != null) _watch.Part = "ground";
        bool roads = _traffic?.HasRoads(at.X, at.Y) != false;
        if (!_surroundings!.Comes(new(at, 0))) return false;
        long began = System.Diagnostics.Stopwatch.GetTimestamp();
        while (!roads && System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds < 4 && Beside.Step()) { }
        return roads;
    }

    /// <summary>Waits for them.</summary>
    internal void NeedRoads(Flat at)
    {
        while (_traffic?.HasRoads(at.X, at.Y) == false) if (!Beside.Step()) Beside.Idle("the roads of the traffic");
    }

    void Arrive((Flat Position, float Heading, float? Height) place)
    {
        _free = _worldMap.Open = false;
        Put(place.Position, place.Heading, "map", place.Height);
    }

    /// <summary>For the automatic runs: puts the car on the road closest to a place, and comes back when it is there.</summary>
    internal void JumpTo(Flat land)
    {
        foreach (var place in Jump(land))
            if (place is { } there) Arrive(there);
            else if (!Beside.Alone) Thread.Sleep(1);
    }

    /// <summary>Over the finished picture.</summary>
    void DrawJump(Matrix? fromWindow = null)
    {
        if (Cover == 0) return;
        _sprites.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: fromWindow);
        _sprites.Draw(_dot, new Rectangle(Point.Zero, WindowSize), new Color(Covers.Jump(WorldMap.Ink.ToVector3().ToNumerics(), Cover, _dark)));
        if (WaitSign is { } sign && Cover == 1)
        {
            WaitSigns++;
            float unit = WindowSize.Y / 720f;
            var middle = new Vector2(WindowSize.X / 2f, WindowSize.Y / 2f);
            var size = _font.MeasureString(sign) * 1.6f * unit;
            _sprites.DrawString(_font, sign, new Vector2(middle.X - size.X / 2, middle.Y + 44 * unit), Color.White, 0, Vector2.Zero, 1.6f * unit, SpriteEffects.None, 0);
            const int dots = 10;
            double turns = System.Diagnostics.Stopwatch.GetElapsedTime(Began).TotalSeconds * 1.2;             // the clock, so that it also turns when the frames are long
            for (int i = 0; i < dots; i++)
            {
                var (sin, cos) = MathF.SinCos(i * MathHelper.TwoPi / dots);
                float late = (float)((turns - (double)i / dots) % 1 + 1) % 1;                                    // 0: the bright one has just come by
                int side = (int)MathF.Round((9 - 4 * late) * unit);
                var at = middle + new Vector2(sin, -cos) * 26 * unit;
                _sprites.Draw(_dot, new Rectangle((int)(at.X - side / 2f), (int)(at.Y - side / 2f), side, side), Color.Lerp(Color.White, WorldMap.Ink, .15f + .75f * late));
            }
        }
        _sprites.End();
    }
}
