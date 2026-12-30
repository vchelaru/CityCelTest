using CarPhysics;
using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>How much of the car stands in the sun: rays from its roof, the part of it that the driver sees, through the models that cast the drawn shadows. The graphics card has no part in it, so nothing waits.</summary>
sealed class Shade(Batch[] batches, params Batch[] own)
{
    readonly Batch[] _casters = batches.Where(b => b.CastsShadow && !own.Contains(b)).ToArray();
    static readonly Vector2[] Roof = Enumerable.Range(0, 8).Select(i => new Vector2(i / 2 / 3f, i % 2 == 0 ? .8f : -.8f)).ToArray();       // ahead from its rear end to its front, 0 to 1, and left, in half widths
    readonly Vector3[] _points = new Vector3[Roof.Length];

    /// <summary>0 to 1. sun: toward the light.</summary>
    public float Lit(in CarState car, CarValues v, Vector3 sun)
    {
        var (sin, cos) = MathF.SinCos(car.Heading);
        for (int i = 0; i < _points.Length; i++)
        {
            float x = (Roof[i].X * (v.RoofBack + v.RoofAhead) - v.RoofBack) * v.Length / 2, y = Roof[i].Y * v.Width / 2;
            _points[i] = new(car.Position.X + x * cos - y * sin, car.Position.Y + x * sin + y * cos, car.Height + v.RoofHeight + .05f);
        }
        return Lit(car.Origin, sun);
    }

    /// <summary>The same around the eye of a camera without a car.</summary>
    public float Lit(Vector3 eye, System.Numerics.Vector2 origin, Vector3 sun)
    {
        for (int i = 0; i < _points.Length; i++) _points[i] = eye + new Vector3(Roof[i], 0);
        return Lit(origin, sun);
    }

    float Lit(System.Numerics.Vector2 origin, Vector3 sun)
    {
        float around = 0;                                             // all points lie this close to the first
        foreach (var p in _points) around = Math.Max(around, Vector3.Distance(p, _points[0]) + .1f);
        int dark = 0;                                                 // a bit for each point
        foreach (var b in _casters)
        {
            var shift = new Vector3(origin.X - b.From.X, origin.Y - b.From.Y, 0);
            int groups = Math.Max(b.Groups.Length, 1);
            for (int g = 0, next = 0; g < groups; g++)
            {
                int from = 0, to = b.Count;
                if (b.Groups.Length > 0)
                {
                    if (next < b.Blocks.Length && b.Blocks[next] is var block && g == block.Start)
                    {
                        next++;
                        if (!Meets(block.Center, block.Radius + around)) { g += block.Count - 1; continue; }
                    }
                    ref readonly var group = ref b.Groups[g];
                    if (!Meets(group.Center, group.Radius + around)) continue;
                    (from, to) = (group.Start, group.Start + group.Count);
                }
                for (int i = from; i < to; i++)
                {
                    if (!Meets(b.Centers[i], b.Radius + around)) continue;
                    for (int k = 0; k < _points.Length; k++)
                        if ((dark >> k & 1) == 0 && b.Model.Blocks(b.Places[i], _points[k] + shift, sun)) dark |= 1 << k;
                }
            }

            bool Meets(Vector3 center, float radius)
            {
                var to = center - _points[0] - shift;
                float ahead = Vector3.Dot(to, sun);
                return ahead > -radius && to.LengthSquared() - ahead * ahead < radius * radius;
            }
        }
        return 1 - System.Numerics.BitOperations.PopCount((uint)dark) / (float)_points.Length;
    }
}
