using System.Numerics;

namespace CarPhysics;

/// <summary>
/// One hit that the car took, for whoever bends it. All directions are the car's own, from its middle on the ground: ahead, left, up. At: the middle of what hit it. Way: of the push,
/// into the car. Speed: how much of it the car lost or gained, in m/s. Wide and High: of what hit it, in m. Slides: only of a fall, how fast the car slid over the ground.
/// Met: only of a hit by another car, the way of the push into that one, in its own directions ahead and left.
/// </summary>
public readonly record struct Blow(Vector3 At, Vector3 Way, float Speed, float Wide, float High, Vector3? Slides = null, Vector2? Met = null)
{
    /// <summary>Where it touches a car of this size, and how far that reaches to both sides. What hit it may go on far beside the car, and its middle too.</summary>
    public (Vector3 At, float Along) On(float length, float width)
    {
        float most = MathF.Abs(Way.X) > MathF.Abs(Way.Y) ? width * .4f : .8f;
        if (Slides != null) return (At, Math.Min(Wide / 2, most));                // of a fall it is the place itself
        var left = Vector2.Normalize(new(-Way.Y, Way.X));
        float middle = Vector2.Dot(new(At.X, At.Y), left), end = (MathF.Abs(left.X) * length + MathF.Abs(left.Y) * width) / 2;
        float from = Math.Clamp(middle - Wide / 2, -end, end), to = Math.Clamp(middle + Wide / 2, -end, end), along = Math.Min((to - from) / 2, most);
        float center = (from + to) / 2, room = (to - from) / 2 - along;            // never below 0, whatever the rounding: Clamp throws when its ends are the wrong way round
        var at = new Vector2(At.X, At.Y) + left * (Math.Clamp(middle, center - room, center + room) - middle);
        // grip turns the push away from the face that was hit
        return (new(Math.Clamp(at.X, -length / 2, length / 2), Math.Clamp(at.Y, -width / 2, width / 2), At.Z), along);
    }
}

/// <summary>The ground stops the body of a car that fell on its roof, a side, its nose or its tail. All directions are the car's own.</summary>
struct Fall
{
    Vector3 _at, _way, _slides;                         // each time its push, of the whole fall
    float _pushes, _step;
    int _steps;

    /// <summary>push: the speed that the ground took there. slides: over the ground.</summary>
    public void Add(Vector3 at, Vector3 way, float push, Vector3 slides)
    {
        (_at, _way, _slides) = (_at + at * push, _way + way * push, _slides + slides * push);
        (_pushes, _step) = (_pushes + push, _step + push);
    }

    /// <summary>At the end of a step: the hit, when it is over.</summary>
    public Blow? End()
    {
        bool on = _step > Car.Presses && ++_steps < Car.Longest;
        _step = 0;
        if (on) return null;
        var fall = this;
        this = default;
        return fall._steps == 0 ? null : new(fall._at / fall._pushes, Vector3.Normalize(fall._way), fall._way.Length(), Car.Endless, Car.Endless, fall._slides / fall._pushes);
    }
}

public sealed partial class Car
{
    internal const float Presses = .3f;                          // m/s in one step from which on something hits, and doesn't only lean against it
    internal const int Longest = 8;                              // steps that a hit goes on at most: a wall that is pushed all the time gives a new one after that
    public const float Endless = 9;                              // m that a wall is wide and high
    internal const float Bumper = .75f;                          // m: how high the front of another car is
    public const float Light = 30;                               // kg: what weighs less slows the car but never bends it, however many of them it drives through

    /// <summary>Called when a hit is over, a few steps after it began.</summary>
    public Action<Blow>? Struck;
    Vector2 _blow, _blowStep;                           // the speed that it changed so far, and in this step, in the car's own directions
    Blow _blowBy;                                       // the strongest part of it
    int _blowSteps;
    Fall _fall;

    /// <summary>arm: to the place that was hit, from the center of mass. from, to: where what hit it ends, to the right and to the left of that place, seen along the push. met: see Blow.</summary>
    void Strikes(Vector2 arm, Vector2 change, float from, float to, float high, Vector2? met = null)
    {
        if (Struck == null) return;
        var ahead = Direction(_heading);
        Vector2 Own(Vector2 v) => new(Vector2.Dot(v, ahead), Vector2.Dot(v, Left(ahead)));
        var own = Own(change);
        _blowStep += own;
        if (own.Length() <= _blowBy.Speed) return;
        var way = Vector2.Normalize(own);
        var at = Own(arm) + new Vector2(Ahead, 0) + Left(way) * ((from + to) / 2);
        _blowBy = new(new(at, Heavy), new(way, 0), own.Length(), to - from, high, Met: met);
    }

    /// <summary>At the end of a step.</summary>
    void EndBlow()
    {
        if (Struck == null) return;
        if (_fall.End() is { } fall) Struck(fall);
        _blow += _blowStep;
        bool on = _blowStep.Length() > Presses && ++_blowSteps < Longest;
        _blowStep = default;
        if (on) return;
        if (_blowSteps > 0 && _blow.LengthSquared() > Presses * Presses) Struck(_blowBy with { Way = new(Vector2.Normalize(_blow), 0), Speed = _blow.Length() });
        (_blow, _blowBy, _blowSteps) = (default, default, 0);
    }

    /// <summary>How far the obstacle at this place goes on to both sides, along Left(n). n: out of it.</summary>
    internal static (float From, float To) Extent(IWorld solid, Vector2 at, Vector2 n, float height)
    {
        const float step = .25f, thin = .1f;
        const int most = 5;
        float Reach(int side)
        {
            for (int k = 1; k <= most; k++)
                if (solid.PushOut(at - n * .06f + Left(n) * (side * step * k), .04f, height) == Vector2.Zero) return side * (thin + step * (k - 1));
            return side * Endless / 2;
        }
        return (Reach(-1), Reach(1));
    }

    /// <summary>What the things that were touched in this step did.</summary>
    void StruckByThings()
    {
        if (Struck == null) return;
        foreach (var (arm, push, body) in Things!.Blows)
        {
            var change = new Vector2(push.X, push.Y) / Values.Mass;
            if (change.LengthSquared() < 1e-4f || Things.Kind(body).Mass < Light) continue;
            var (from, to, top) = Things.Across(body, Left(Vector2.Normalize(change)));
            bool drives = Things.Kind(body).Spring > 0, car = drives && top < 1.9f;
            // from the place that was hit instead of its own middle
            float shift = Vector2.Dot(new Vector2(arm.X, arm.Y) - Things.Middle(body, _origin) + Mass, Left(Vector2.Normalize(change)));
            Strikes(new(arm.X, arm.Y), change, from - shift, to - shift, car ? Bumper : top, drives ? Things.Pushed(body, -change) : null);
        }
    }

    Vector2 Mass => _position + Direction(_heading) * Ahead;
}
