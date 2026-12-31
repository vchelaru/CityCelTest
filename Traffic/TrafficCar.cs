using System.Numerics;
using CarPhysics;

namespace Traffic;

/// <summary>A model that traffic uses, in meters from the middle of the model along it. Axles, and half the distance between the wheels of one.</summary>
public sealed record CarKind(string Model, float Nose, float Tail, float Half, float Front, float Rear, float Track, string[] Colors, MovableKind Body)
{
    /// <summary>Of the model "wheel".</summary>
    public const float WheelRadius = .29f;
    /// <summary>The model of its wheels, and their radius.</summary>
    public string Wheel { get; init; } = "wheel";
    public float Radius { get; init; } = WheelRadius;
    /// <summary>Where its headlamps shine: how far from the middle, and how high.</summary>
    public (float Side, float Height) Lamps { get; init; } = (Half - .28f, .6f);
    /// <summary>It keeps to wide roads where it can, and parks nowhere.</summary>
    public bool Wide => Half > .9f;
    public float Length => Nose - Tail;
    public float Wheelbase => Front - Rear;

    static CarKind Of(string model, float nose, float tail, float half, float front, float rear, Vector2[] side, float mass, float spring, params string[] colors) =>
        new(model, nose, tail, half, front, rear, half - .1f, colors, new(model, mass, Solid.Profile(side, 2 * half, new((nose + tail) / 2 + .1f, 0, .48f), new(.4f, 1.1f, 1.2f)))
        {
            // as a parked car that is hit: its brakes are half on
            Grip = .4f, Bounce = .15f, Drag = .02f, GripAlong = .25f, GripAcross = .75f, Spring = spring, WheelRadius = WheelRadius,
            Wheels = [new(front, half - .1f, 0), new(front, .1f - half, 0), new(rear, half - .1f, 0), new(rear, .1f - half, 0)],
        });

    /// <summary>Half the width, and the outline from the side, as kit.py in art/ draws them.</summary>
    public static readonly CarKind[] All =
    [
        Of("carbody", 1.5f, -1.52f, .73f, .98f, -.95f, [new(-1.5f, .24f), new(1.45f, .24f), new(1.5f, .45f), new(1.46f, .7f), new(.4f, 1.5f), new(-1.38f, 1.5f), new(-1.52f, .6f)], 700, 1.5f,
            "teal", "yellow", "gray", "white", "blue", "green", "pink"),
        Of("taxibody", 1.95f, -2.02f, .81f, 1.28f, -1.22f, [new(-1.95f, .24f), new(1.89f, .24f), new(1.95f, .45f), new(1.91f, .7f), new(.6f, 1.5f), new(-1.1f, 1.5f), new(-2.02f, .6f)], 1100, 1.35f, "-"),
        Of("truckbody", 1.65f, -1.65f, .74f, .92f, -.95f, [new(-1.62f, .3f), new(1.6f, .3f), new(1.65f, .5f), new(1.6f, 1.2f), new(1.3f, 1.72f), new(.3f, 1.72f), new(-1.65f, .9f)], 750, 1.15f, "-"),
        Delivery,
    ];

    /// <summary>A delivery truck with a tall closed box, loaded: heavy, and its weight is high up.</summary>
    static CarKind Delivery
    {
        get
        {
            const float half = 1.05f, front = 1.95f, rear = -1.4f, track = .88f, radius = .37f;
            Vector2[] side = [new(-3.05f, .45f), new(3f, .35f), new(3.1f, .6f), new(3f, 1.2f), new(2.6f, 2.14f), new(1.35f, 2.9f), new(-3.1f, 2.9f)];
            return new("carbody_boxtruck", 3.1f, -3.1f, half, front, rear, track, ["blue", "white", "green"], new("carbody_boxtruck", 3500, Solid.Profile(side, 2 * half, new(.25f, 0, 1.1f), new(.8f, 3.6f, 3.6f)))
            {
                Grip = .4f, Bounce = .15f, Drag = .02f, GripAlong = .6f, GripAcross = .8f, Spring = 1.3f, WheelRadius = radius, Catches = 2.2f,
                Wheels = [new(front, track, 0), new(front, -track, 0), new(rear, track, 0), new(rear, -track, 0)],
            }) { Wheel = "wheel_boxtruck", Radius = radius, Lamps = (.59f, .76f) };
        }
    }
}

/// <summary>A place on the way of a car that turns around. Back: it gets there backward.</summary>
record struct Swing(double X, double Y, float Z, float Heading, float Steer, bool Back);

public enum Doing { Driving, Parked, Hit, Away }

/// <summary>One car of the traffic, for whoever wants to follow it. Cars moves it.</summary>
public sealed class TrafficCar(int number, int body, CarKind kind, string color)
{
    public readonly int Number = number;
    /// <summary>Its number in Movables.</summary>
    public readonly int Body = body;
    public readonly CarKind Kind = kind;
    public readonly string Color = color;

    /// <summary>The middle of the model on the ground, from 0,0.</summary>
    public double X { get; internal set; }
    public double Y { get; internal set; }
    public float Height { get; internal set; }
    public float Heading { get; internal set; }
    public float Pitch { get; internal set; }
    public float Speed { get; internal set; }
    /// <summary>Of its front wheels, to the left, and the meters that all of them have rolled.</summary>
    public float Steer { get; internal set; }
    public float Rolled { get; internal set; }
    public Doing Doing { get; internal set; } = Doing.Away;
    /// <summary>It stays in the world however far away the player is.</summary>
    public bool Keep;
    /// <summary>Another number each time that it comes into the world.</summary>
    public byte Came { get; internal set; }
    /// <summary>It was hit so hard that it never drives again, until it has left the world.</summary>
    public bool Wrecked { get; set; }
    /// <summary>The player whose computer says how it moves, because that one hit it. 0: this one.</summary>
    public int By { get; internal set; }

    /// <summary>The hub it is going to, and the space there once it has chosen one. Parked: where it stands.</summary>
    public int GoalHub { get; internal set; } = -1;
    public Space? Goal { get; internal set; }
    /// <summary>Trips that it has finished.</summary>
    public int Trips { get; internal set; }

    // ---- its way: the links, the one that its middle is on, and how far along that one it is
    internal readonly List<Link> Route = new(256);
    internal int At;
    internal float S;
    internal float Gas;                                  // m/s2 until it thinks again
    internal long Until, Still, HitAt;                   // steps: when a parked car leaves; since when it hasn't moved; since when it lies there
    internal double StillX, StillY;
    internal readonly List<Link> Held = new(16);          // turns that it may drive, or is on
    internal Link? Wants;                                // the turn that it waits for
    internal long WantsSince;
    internal Crossing? WaitsAt;                          // the crossing at which it has waited since then
    internal float WantsIn;                              // seconds to its line
    internal bool Stuck;                                 // it couldn't leave the crossing
    internal int Blocker = Nobody;                       // what it brakes for: a car, or one of these
    internal float Gap;
    internal float Free;                                 // m that it can go on, as far as it knows
    /// <summary>The car that it waits for, at a crossing or behind it, or below 0.</summary>
    public int WaitsFor { get; internal set; } = Nobody;
    /// <summary>Seconds since it last moved a meter, unless it is parked.</summary>
    public float Stands { get; internal set; }
    /// <summary>Of this trip so far: seconds since it set off, and those that its way takes without anybody else.</summary>
    public float Took { get; internal set; }
    public float Needs { get; internal set; }
    internal bool Merges;                                // it stands and waits for a gap to change lanes
    internal bool Around;                                // it drives around something, on the link that it is on
    internal bool Blocked;                               // something stands before it, or before those ahead of it, and none of them gets past
    // ---- while it turns around: the poses that it goes through, the one that it is at, m from there, and the step in which it may go on
    internal readonly List<Swing> Swings = new();
    internal int SwingAt;
    internal float SwingOn;
    internal long Pause;
    internal bool SwingFree;
    internal bool Turned;                                // until it is in the lane back
    internal float WayX, WayY;                           // ahead
    internal const int Nobody = -1, Player = -2, Thing = -3;

    /// <summary>The side on which it blinks: 1 left, -1 right, 0 not at all. Lit in Cars says whether the lamps are on.</summary>
    public int Signal { get; internal set; }
    internal long SignalSince;                           // step
    internal Link? SignalFor;                            // what it is going to do

    /// <summary>What it does and why, for a person.</summary>
    public string Why { get; internal set; } = "";
    /// <summary>The link that it is on.</summary>
    public Link? On => Doing is Doing.Driving && At < Route.Count ? Route[At] : null;
    /// <summary>Along On.</summary>
    public float Along => S;

    /// <summary>Meters to the end of the way that it has planned so far.</summary>
    public float Left
    {
        get
        {
            float left = -S;
            for (int i = At; i < Route.Count; i++) left += Route[i].Length;
            return left;
        }
    }
}
