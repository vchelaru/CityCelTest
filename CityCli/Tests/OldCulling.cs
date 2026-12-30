using CityCelTest;
using Microsoft.Xna.Framework;

namespace CityCli.Tests;

/// <summary>What is drawn, found in the plain way that was in the game before culling was made faster. What the game finds must be the same, copy by copy.</summary>
static class OldCulling
{
    /// <summary>CelModel.Closest, from every triangle.</summary>
    public static float Closest(CelModel model, in Copy copy, Vector3 eye, in Matrix viewProjection, float most)
    {
        eye = Vector3.TransformNormal(eye - new Vector3(copy.Place.X, copy.Place.Y, copy.Place.Z), copy.Back);
        var m = copy.Turn * viewProjection;
        Span<Vector3> face = stackalloc Vector3[8], cut = stackalloc Vector3[8];
        for (int t = 0; t < model.Triangles; t++)
        {
            var (a0, b0, c0) = model.Triangle(t);
            (face[0], face[1], face[2]) = (Clip(a0 - eye), Clip(b0 - eye), Clip(c0 - eye));
            if (Math.Min(face[0].Z, Math.Min(face[1].Z, face[2].Z)) >= most) continue;
            int count = 3;
            for (int side = 0; side < 4 && count > 0; side++)
            {
                float Inside(Vector3 p) => p.Z + (side < 2 ? p.X : p.Y) * (side % 2 * 2 - 1);
                int left = 0;
                for (int k = 0; k < count; k++)
                {
                    Vector3 p = face[k], q = face[(k + 1) % count];
                    float a = Inside(p), b = Inside(q);
                    if (a >= 0) cut[left++] = p;
                    if (a >= 0 != b >= 0) cut[left++] = p + (q - p) * (a / (a - b));
                }
                cut[..left].CopyTo(face);
                count = left;
            }
            for (int k = 0; k < count; k++) most = Math.Min(most, face[k].Z);
        }
        return most;

        Vector3 Clip(Vector3 p) => new(p.X * m.M11 + p.Y * m.M21 + p.Z * m.M31, p.X * m.M12 + p.Y * m.M22 + p.Z * m.M32, p.X * m.M14 + p.Y * m.M24 + p.Z * m.M34);
    }
}
