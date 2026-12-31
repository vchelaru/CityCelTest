using System.Numerics;

namespace CityCelTest;

/// <summary>Places all over the outside of a car, each with the way it faces, where the rain can hit it. They count from the car, x ahead.</summary>
public sealed class RainSkin((Vector3 At, Vector3 Faces)[] places)
{
    public readonly (Vector3 At, Vector3 Faces)[] Places = places;

    /// <summary>As close to each other everywhere, and none that something of the car covers, or on its floor.</summary>
    internal static RainSkin Of(CelModel model)
    {
        const int many = 500;
        var sums = new float[model.Reflections];
        float sum = 0;
        for (int i = 0; i < sums.Length; i++)
        {
            var (a, b, c) = model.Triangle(i);
            sums[i] = sum += Microsoft.Xna.Framework.Vector3.Cross(b - a, c - a).Length();
        }
        var rnd = new Random(11);
        List<(Vector3, Vector3)> places = [];
        for (int i = 0; i < many; i++)
        {
            int at = Array.BinarySearch(sums, rnd.NextSingle() * sum);
            float u = rnd.NextSingle(), v = rnd.NextSingle();
            if (u + v > 1) (u, v) = (1 - u, 1 - v);
            var (a, b, c) = model.Triangle(Math.Min(at < 0 ? ~at : at, sums.Length - 1));
            var faces = Microsoft.Xna.Framework.Vector3.Normalize(Microsoft.Xna.Framework.Vector3.Cross(b - a, c - a));
            var p = a + (b - a) * u + (c - a) * v;
            if (faces.Z > -.3f && float.IsPositiveInfinity(model.Hit(p, faces, 0, model.Reflections * 3))) places.Add((p.ToNumerics(), faces.ToNumerics()));
        }
        return new([.. places]);
    }
}
