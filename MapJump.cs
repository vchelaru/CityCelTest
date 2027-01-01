using CityGen;
using Microsoft.Xna.Framework;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>
/// Puts the car somewhere else: a guest beside the host, or a run on the road closest to a place. The road is found and the land there is made beside the game, while the picture fades out.
/// Once the screen is covered and the land is there, the car stands there and the picture fades in. Until then the car and all keys but Escape wait, so that nothing else can move the car.
/// </summary>
public sealed partial class CityGame
{
    const float Fade = .15f;                 // s, out and in again
    IEnumerator<(Flat Position, float Heading, float? Height)?>? _jump;
    /// <summary>How far the screen is covered, 0 to 1.</summary>
    internal float Cover { get; private set; }
    int _held;                               // frames that stay covered: the first ones of a new place take longer

    /// <summary>How often the car was sent somewhere else.</summary>
    internal int Jumped { get; private set; }

    void BeginJump(IEnumerable<(Flat Position, float Heading, float? Height)?> way)
    {
        Jumped++;
        _held = 0;
        _jump = way.GetEnumerator();
        _jump.MoveNext();
    }

    /// <summary>In every frame. True: the car is on its way, and nothing else happens.</summary>
    bool GoOnJumping(float seconds)
    {
        float step = Math.Min(seconds, 1 / 30f);                              // after a long frame it goes on from where it was
        if (_jump == null)
        {
            if (_held > 0) _held--;
            else Cover = Math.Max(Cover - step / Fade, 0);
            return false;
        }
        Cover = Math.Min(Cover + step / Fade, 1);
        if (_jump.Current == null) _jump.MoveNext();
        if (_jump.Current is not { } place || Cover < 1) return true;
        (_jump, _held) = (null, 2);
        Arrive(place);
        return true;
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
        int closest = Enumerable.Range(0, _source.Regions.Count).MinBy(i => Surroundings.Distance(_source.Regions[i].Land, land));
        var built = _source.Ask(closest);
        while (!built.IsCompleted) { Beside.Step(); yield return null; }
        var finds = Beside.Do(LaneSpots.Around(built.GetAwaiter().GetResult().Region, _car.Values.Length, land));
        while (!finds.IsCompleted) { Beside.Step(); yield return null; }
        yield return finds.GetAwaiter().GetResult();
    }

    /// <summary>One short turn in each frame. True: the ground there is ready, and the roads of the traffic. In a browser the first step after a jump took 0.8 s for these.</summary>
    bool Comes(Flat at)
    {
        bool roads = _traffic?.HasRoads(at.X, at.Y) != false;
        if (!_surroundings!.Comes(new(at, 0))) return false;
        long began = System.Diagnostics.Stopwatch.GetTimestamp();
        while (!roads && System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds < 4 && Beside.Step()) { }
        return roads;
    }

    /// <summary>Waits for them.</summary>
    internal void NeedRoads(Flat at)
    {
        while (_traffic?.HasRoads(at.X, at.Y) == false) if (!Beside.Step()) Thread.Sleep(1);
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
    void DrawJump()
    {
        if (Cover == 0) return;
        _sprites.Begin();
        _sprites.Draw(_dot, new Rectangle(Point.Zero, WindowSize), WorldMap.Ink * (Cover * Cover));
        _sprites.End();
    }
}
