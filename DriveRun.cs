using System.Numerics;
using CarPhysics;
using Traffic;

namespace CityCelTest;

/// <summary>
/// A drive without a person: the car, the world and the traffic of the game, driven by inputs and written down as an ordinary recording. A later one goes on
/// where another ended, and its recording has both. No graphics.
/// </summary>
/// <param name="folder">Of its own for each drive: SessionLog deletes the older recordings of its folder.</param>
/// <param name="world">Makes the world of a city, from its text files.</param>
public sealed class DriveRun(string folder, Func<List<(string Name, string Text)>, IWorld> world) : IDisposable
{
    readonly SessionLog _log = new(folder);
    readonly Driven _driven = new(world);
    public string Path => _log.Path;
    public Car Car => _driven.Car;
    public Cars? Traffic => _driven.Traffic;
    /// <summary>Of the whole drive.</summary>
    public readonly List<SessionStep> Steps = new();

    /// <summary>What the car, the world and everything in it is made of, and where the car stands.</summary>
    public void Begin((string, string)[] car, (string, string)[] city, Placed[] things, string traffic, Vector2 at, float heading, Func<IWorld, float> height)
    {
        void Take(string text, params (string, string)[] files) => this.Take(new(1, text, files.ToList()));
        Take("car", car);
        Take("city", city);
        Take("things", ("things.txt", Things.ToText(things)));
        Take("traffic", ("traffic.txt", traffic));
        Take(SessionLog.PlacedText("drive", at, heading, height(Car.World)));
    }

    /// <summary>All of an earlier drive again. False: with the code of today it goes another way.</summary>
    public bool Begin(Session before)
    {
        int next = 0;
        foreach (var step in before.Steps)
        {
            for (; next < before.Events.Count && before.Events[next].Step <= step.Number; next++) Take(before.Events[next]);
            Go(step.Input);
            if (!Steps[^1].Same(step)) return false;
        }
        return true;
    }

    /// <summary>The wind at the ground from the next step on.</summary>
    public void Blow(Vector2 wind)
    {
        if (wind != Car.Wind) Take(new(Steps.Count + 1, SessionLog.WindText(wind), []));
    }

    void Take(Session.Event e)
    {
        _log.Take(e);
        _driven.Take(e);
    }

    /// <summary>One step.</summary>
    public void Go(DriverInput input)
    {
        Car.Advance(input, Car.Step);
        _log.Input = input;
        _log.Step(Car);
        Steps.Add(SessionStep.Of(Steps.Count + 1, input, Car));
    }

    public void Dispose() => _log.Dispose();
}
