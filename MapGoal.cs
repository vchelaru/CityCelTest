using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>
/// The open map in the game, and the destination that a click or A sets on it: on the closest road, or where a sign or a goal of a quest stands for. The line leads there as to a quest.
/// It goes when the car arrives, or with a click on its flag. Only this computer knows of it. A double click or X puts the car there at once.
/// </summary>
public sealed partial class CityGame
{
    const float Arrived = 14;                // m: from any lane of the road that it is on

    /// <summary>Where the player wants to go.</summary>
    internal Flat? Destination { get; private set; }
    IEnumerator<Flat?>? _toRoad;             // looks for the road closest to it

    (Flat Place, Flat? Destination, IEnumerator<Flat?>? ToRoad)? _click;     // the last click, and what it replaced: a double click takes that back

    /// <summary>Where the line leads: the player's own destination first, and then that of the quest.</summary>
    Flat? Leads => EventLeads ?? Destination ?? Goal;
    /// <summary>For tests: where the line that is on the maps leads.</summary>
    internal Flat? LineTo => Line is { Leads: true } line ? line.Goal : null;
    /// <summary>For tests: the road closest to the destination is found, and so is the line to it. Both are looked for beside the game, which takes longer on a busy computer.</summary>
    internal bool LineFound => _toRoad == null && LineTo == Leads;

    /// <summary>One frame of the open map.</summary>
    void MoveMap(KeyboardState keys, MouseState mouse, MouseState lastMouse, GamePadState pad, GamePadState lastPad, float seconds)
    {
        _worldMap.Look(_source, _around, WindowSize, _car.State.InWorld);
        _worldMap.Story = _storyMode;
        if (_worldMap.Hand.Step(keys, mouse, lastMouse, pad, lastPad, _car.Handling.DeadZone, _worldMap.Targets, _car.State.InWorld, seconds) is not { } at) return;
        if (_worldMap.Hand.Fast && (_storyMode || EventOff(Online.Held.Jump))) return;       // in the story the player drives there
        if (InEvent && EventLeads != null) return;                       // the line leads to the end of the event
        if (_worldMap.Hand is { Fast: true, Pad: false } && _click is { } first)
        {
            (Destination, _toRoad, _click) = (first.Destination, first.ToRoad, null);
            BeginJump(Jump(first.Place));
            return;
        }
        var sign = _worldMap.Hand.Under(at, _worldMap.Targets)?.Place;
        bool again = Destination is { } old && (sign == old || WorldMap.OnFlag(_worldMap.Now.ToPicture(old.X, old.Y), at, WindowSize));
        var place = again ? Destination!.Value : sign ?? _worldMap.Now.ToLand(at);
        if (_worldMap.Hand.Fast)
        {
            BeginJump(Jump(place));
            return;
        }
        _click = (place, Destination, _toRoad);
        (Destination, _toRoad) = (again ? null : place, null);
        if (!again && sign == null) _toRoad = Road(Destination!.Value).GetEnumerator();
    }

    /// <summary>Every frame: the flag goes to the closest road as soon as that is found, and away when the car is there.</summary>
    void StepDestination()
    {
        if (_toRoad != null)
        {
            _toRoad.MoveNext();
            if (_toRoad.Current is not { } road) return;
            (Destination, _toRoad) = (road, null);
        }
        if (!_worldMap.Open && Destination is { } to && Flat.Distance(to, _car.State.InWorld) < Arrived) Destination = null;
    }

    IEnumerable<Flat?> Road(Flat land)
    {
        foreach (var spots in Spots(land))
            if (spots == null) yield return null;
            else yield return LaneSpots.First(spots, null, _car.Values).Position;
    }

    /// <summary>Where the player can do something now, for the map: the places to drive into and the talks that wait, and the player's home. Each with the name of the place, never with what to do there.</summary>
    IEnumerable<Sight> Openings() => _story.Signs.Select(s => new Sight((s.Sign ?? s.Opens ?? (s.Plays != null ? MapSigns.Job : MapSigns.Talk)) + (_story.IsOpen(s) ? "" : MapSigns.Closed), s.Place.X, s.Place.Y, (s.Called ?? "") + (_story.IsOpen(s) ? "" : $" (closed, open {s.Hours})")));
}
