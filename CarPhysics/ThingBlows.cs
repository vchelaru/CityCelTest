using System.Numerics;

namespace CarPhysics;

/// <summary>The hits that the other cars take, as Car has them for the one that is driven.</summary>
public sealed partial class Movables
{
    /// <summary>Of one hit, while it goes on.</summary>
    struct Struck
    {
        public Vector3 Normal;                          // of the strongest, into the car
        public Vector3 Arms;                            // of this step: the places, each times its push, and all pushes together
        public float Pushes, Most;
        public int By;                                  // the strongest came from this one
        public Vector2 Change;                          // of the speed so far, ahead and left
        public Blow Strongest;
        public int Steps;
    }

    /// <summary>Called when a hit on a car is over, with its number.</summary>
    public Action<int, Blow>? Hurt;
    Solid? _hitter;                                     // the shape of the car that is driven

    void Strikes(in Contact c, Vector3 push)
    {
        if (MathF.Abs(c.Normal.Z) > .5f)                 // what it stands on, or what stands on it
        {
            if (c.B == Ground) Falls(ref _bodies[c.A], c);
            return;
        }
        float hard = push.Length();
        One(ref _bodies[c.A], c.ArmA, c.B, c.Normal);
        if (c.B != Ground && c.B != Count) One(ref _bodies[c.B], c.ArmB, c.A, -c.Normal);

        void One(ref Body b, Vector3 arm, int by, Vector3 normal)
        {
            if (b.Kind.Spring == 0) return;
            b.Hit.Arms += arm * hard;
            b.Hit.Pushes += hard;
            if (hard > b.Hit.Most) (b.Hit.Most, b.Hit.By, b.Hit.Normal) = (hard, by, normal);
        }
    }

    /// <summary>Of its body, and not of its wheels.</summary>
    static void Falls(ref Body b, in Contact c)
    {
        var at = b.Axes.In(c.ArmA) + b.Kind.Solid.Center;
        if (b.Kind.Spring == 0 || at.Z < .2f) return;
        var slides = b.VelocityAt(c.ArmA);
        b.Fall.Add(at, b.Axes.In(c.Normal), c.Push / b.Kind.Mass, b.Axes.In(slides - c.Normal * Vector3.Dot(slides, c.Normal)));
    }

    /// <summary>At the end of a step, for one car.</summary>
    void EndBlow(int i)
    {
        ref var b = ref _bodies[i];
        ref var hit = ref b.Hit;
        if (b.Fall.End() is { } fall) Hurt!(i, fall);
        bool on = b.Knocked > Car.Presses && hit.Pushes > 0 && b.Axes.Z.Z > .7f;
        if (on)
        {
            var change = b.Shoved + new Vector2(Vector3.Dot(b.Stopped, b.Axes.X), Vector3.Dot(b.Stopped, b.Axes.Y));
            hit.Change += change;
            if (b.Knocked > hit.Strongest.Speed) hit.Strongest = At(b, hit, Vector2.Normalize(change));
            hit.Steps++;
        }
        (hit.Arms, hit.Pushes, hit.Most) = (default, 0, 0);
        if (hit.Steps == 0 || on && hit.Steps < Car.Longest) return;
        var blow = hit.Strongest with { Way = new(Vector2.Normalize(hit.Change), 0), Speed = hit.Change.Length() };
        hit = default;
        if (blow.Speed > Car.Presses) Hurt!(i, blow);
    }

    /// <summary>way: of the push, in the car's own directions.</summary>
    Blow At(in Body b, in Struck hit, Vector2 way)
    {
        var arm = hit.Arms / hit.Pushes;
        // the sides are those of the face that was hit: the grip turns the push itself
        var push = Vector2.Normalize(new(hit.Normal.X, hit.Normal.Y));
        var left = new Vector2(-push.Y, push.X);
        var at = new Vector2(b.At.X + arm.X, b.At.Y + arm.Y);
        float from, to, high;
        if (hit.By == Ground) ((from, to), high) = (Car.Extent(_world, at, push, b.At.Z + arm.Z), Car.Endless);
        else
        {
            ref readonly var o = ref _bodies[hit.By];
            float shift = Vector2.Dot(at - new Vector2(o.At.X, o.At.Y), left);
            (from, to, high) = Across(hit.By == Count ? _hitter! : o.Kind.Solid, hit.By == Count ? Turned.Of(o.Turn) : o.Axes, left);
            (from, to) = (from - shift, to - shift);
            if ((hit.By == Count || o.Kind.Spring > 0) && high < 1.9f) high = Car.Bumper;
        }
        var own = b.Axes.In(arm) + b.Kind.Solid.Center;
        var side = b.Axes.In(new Vector3(left * ((from + to) / 2), 0));
        return new(new(own.X + side.X, own.Y + side.Y, own.Z), new(way, 0), b.Knocked, to - from, high);
    }
}
