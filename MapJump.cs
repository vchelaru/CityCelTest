using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>
/// A click on the map. A ring shows at once where it was and moves to the road that the car goes to, while the map fades out. The road is found and the land there is made beside the game.
/// Once the screen is covered and the land is there, the car stands there and the picture fades in. Until then the car and all keys but Escape wait, so that nothing else can move the car.
/// </summary>
public sealed partial class CityGame
{
    const float Fade = .15f;                 // s, out and in again
    IEnumerator<(Flat Position, float Heading, float? Height)?>? _jump;
    /// <summary>How far the screen is covered, 0 to 1.</summary>
    internal float Cover { get; private set; }
    /// <summary>Where the ring is, in pixels, from the click until the car is there.</summary>
    internal Vector2? Ringed { get; private set; }
    Vector2 _ringTo;
    float _ringTurn;
    int _held;                               // frames that stay covered: the first ones of a new place take longer

    /// <summary>One frame of the open map.</summary>
    void MoveMap(KeyboardState keys, MouseState mouse, MouseState lastMouse, GamePadState pad, GamePadState lastPad, float seconds)
    {
        _worldMap.Look(_source, _around, WindowSize, _car.State.InWorld);
        if (_worldMap.Hand.Step(keys, mouse, lastMouse, pad, lastPad, _car.Handling.DeadZone, _worldMap.Targets, _car.State.InWorld, seconds) is { } chosen) BeginJump(((Vector2)chosen).ToPoint());
    }

    /// <summary>The places that the player can drive into, for the map.</summary>
    IEnumerable<Sight> Openings() => _story.Book.Spots.Where(s => s.Opens != null).Select(s => new Sight(s.Opens!, s.Place.X, s.Place.Y));

    void BeginJump(Point pixel)
    {
        Ringed = _ringTo = pixel.ToVector2();
        (_ringTurn, _held) = (0, 0);
        _jump = Jump(_worldMap.Hand.Place(new(pixel.X, pixel.Y), _worldMap.Targets)).GetEnumerator();
        _jump.MoveNext();
    }

    /// <summary>The same without a click.</summary>
    void BeginJump(IEnumerable<(Flat Position, float Heading, float? Height)?> way)
    {
        (Ringed, _held) = (null, 0);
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
        if (Ringed is { } ring) Ringed = Vector2.Lerp(ring, _ringTo, 1 - MathF.Exp(-20 * step));
        _ringTurn += step;
        if (_jump.Current == null) _jump.MoveNext();
        if (_jump.Current is not { } place || Cover < 1) return true;
        (_jump, Ringed, _held) = (null, null, 2);
        Arrive(place);
        return true;
    }

    /// <summary>Finds the road that is closest to this place, and gets the land there. Null in every turn until all is ready, and then where the car goes.</summary>
    IEnumerable<(Flat Position, float Heading, float? Height)?> Jump(Flat land)
    {
        var view = _worldMap.Now;
        int closest = Enumerable.Range(0, _source.Regions.Count).MinBy(i => Surroundings.Distance(_source.Regions[i].Land, land));
        var built = _source.Ask(closest);
        while (!built.IsCompleted) { Beside.Step(); yield return null; }
        var finds = Beside.Do(LaneSpots.Around(built.GetAwaiter().GetResult().Region, _car.Values.Length, land));
        while (!finds.IsCompleted) { Beside.Step(); yield return null; }
        var spots = finds.GetAwaiter().GetResult();
        var road = LaneSpots.First(spots, null, _car.Values).Position;
        _ringTo = view.ToPicture(road.X, road.Y);
        while (!_surroundings!.Comes(new(road, 0))) yield return null;
        var (at, heading) = LaneSpots.First(spots, _world, _car.Values);
        yield return (at, heading, null);
    }

    void Arrive((Flat Position, float Heading, float? Height) place)
    {
        _free = _worldMap.Open = false;
        Put(place.Position, place.Heading, "map", place.Height);
    }

    /// <summary>All of a click on the map before it returns, as the automatic runs do.</summary>
    internal void ClickMap(Point pixel)
    {
        foreach (var place in Jump(_worldMap.Now.ToLand(new(pixel.X, pixel.Y))))
            if (place is { } there) Arrive(there);
            else if (!Beside.Alone) Thread.Sleep(1);
    }

    /// <summary>Over the finished picture.</summary>
    void DrawJump()
    {
        if (Cover == 0 && Ringed == null) return;
        _sprites.Begin();
        _sprites.Draw(_dot, new Rectangle(Point.Zero, WindowSize), WorldMap.Ink * (Cover * Cover));
        if (Ringed is { } at)
        {
            float unit = MapLabels.Unit(WindowSize.X, WindowSize.Y), radius = (34 - 12 * Cover) * unit;
            Ring(at, 1, radius, 8 * unit, WorldMap.Ink);
            Ring(at, 1, radius, 4 * unit, WorldMap.Yellow, Math.Max(_ringTurn - Fade, 0));
        }
        _sprites.End();
    }
}
