using System.Numerics;
using CarPhysics;

namespace CityCelTest;

/// <summary>Where another car can take the place of this one. No graphics.</summary>
public static class CarSwap
{
    const float Farthest = 14, Apart = .5f;                  // m
    const float Soon = 1.5f;                                 // s in which no car of the traffic drives into it at another place

    /// <summary>As close to the car as the other one can stand: on its wheels, in nothing solid, in no car of the traffic and not just before one, and with nothing solid between. Null: nowhere near. nearest: at least so far away, and rather behind it, when the car itself stays.</summary>
    public static (Vector2 Position, float Heading, float Height)? Spot(Car car, CarValues other, float nearest = 0)
    {
        var s = car.Latest;
        var probe = new Car(other, car.World, car.Handling) { Things = car.Things };
        var near = car.World.From(s.Origin);
        // a car on its roof has its bottom up
        float top = s.Height + 1, ground = near.GroundAt(s.Position, top).Height;
        for (float far = nearest; far <= nearest + Farthest; far += Apart)
        {
            int ways = far == 0 ? 1 : 16;
            for (int k = 0; k < ways; k++)
            {
                int i = nearest == 0 ? k : ways / 2 + (k % 2 == 0 ? k / 2 : -(k + 1) / 2);          // from behind to both sides
                var to = far * new Vector2(MathF.Cos(s.Heading + i * MathF.Tau / ways), MathF.Sin(s.Heading + i * MathF.Tau / ways));
                if (Way(near, s.Position, to, ground) is not { } height) continue;
                probe.Place(s.Position + to, s.Heading, height, s.Origin);
                if (Stands(probe, other, far > 0 ? Soon : 0)) return (s.Origin + s.Position + to, s.Heading, height);
            }
        }
        return null;
    }

    /// <summary>The height of the ground there, or null when something solid or a drop is on the way.</summary>
    static float? Way(IWorld near, Vector2 from, Vector2 by, float height)
    {
        int steps = (int)MathF.Ceiling(by.Length() / .25f);
        for (int i = 1; i <= steps; i++)
        {
            var at = from + by * i / steps;
            float next = near.GroundAt(at, height + .5f).Height;
            if (MathF.Abs(next - height) > .3f || near.PushOut(at, .2f, next) != Vector2.Zero) return null;
            height = next;
        }
        return height;
    }

    static bool Stands(Car car, CarValues v, float soon)
    {
        const float steepest = .5f, uneven = .2f;            // m that a wheel may stand above or below the plane of the others: a curb
        if (car.Blocked() || car.InThings(soon)) return false;
        var s = car.Latest;
        if (MathF.Abs(s.Pitch) > steepest || MathF.Abs(s.Roll) > steepest) return false;
        float middle = (s.Wheels.X + s.Wheels.Y + s.Wheels.Z + s.Wheels.W) / 4, ahead = -MathF.Tan(s.Pitch) * v.Wheelbase / 2, left = MathF.Tan(s.Roll) * v.Track / 2;
        for (int i = 0; i < 4; i++)
            if (MathF.Abs(s.Wheels[i] - middle - (i < 2 ? ahead : -ahead) - ((i & 1) == 0 ? left : -left)) > uneven) return false;
        return true;
    }
}
