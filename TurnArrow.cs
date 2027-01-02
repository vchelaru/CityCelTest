using System.Numerics;
using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>
/// The arrow for the next turn as a shape with depth: it lies flat, as a mark on the road ahead, and swings to the side of the turn. Chevrons flow along its
/// shaft toward its head. Its corners are made anew for each frame into the same array, in the order in which they are drawn, since nothing sorts them later:
/// the line of ink around it, its sides, the far ones first, and its top. No graphics.
/// </summary>
public static class TurnArrow
{
    public enum Paint : byte { Ink, White, Pink, Side, Shade }

    public readonly record struct Corner(Vector3 At, Paint Paint);

    /// <summary>The most corners that Make fills.</summary>
    public const int Most = 3 * (3 * 5 + 2 * 14 + 2 * 7 + 3 * 4);
    const float Thick = .13f, Hull = .075f, Chevrons = 3;
    /// <summary>From where the camera looks at it, in its own lengths: the arrow is 2 long.</summary>
    public const float Away = 6.2f;

    static readonly Flat[] Shape = [new(-.2f, -1), new(.2f, -1), new(.2f, .12f), new(.62f, .12f), new(0, 1), new(-.62f, .12f), new(-.2f, .12f)];
    static readonly int[] Faces = [0, 1, 2, 0, 2, 6, 3, 4, 5];
    static readonly Flat[] Around = Grown(Shape, Hull), Edge = Grown(Shape, -.03f), Inside = Grown(Shape, -.095f);
    static readonly Flat[] Chevron = [new(-1, -1.1f), new(0, -.1f), new(1, -1.1f), new(1, -.3f), new(0, .7f), new(-1, -.3f)];
    static readonly int[] ChevronFaces = [0, 1, 4, 0, 4, 5, 1, 2, 3, 1, 3, 4];

    static Flat[] Grown(Flat[] shape, float by)
    {
        var grown = new Flat[shape.Length];
        for (int i = 0; i < shape.Length; i++)
        {
            Flat before = shape[(i + shape.Length - 1) % shape.Length], here = shape[i], after = shape[(i + 1) % shape.Length];
            Flat n1 = Flat.Normalize(new(here.Y - before.Y, before.X - here.X)), n2 = Flat.Normalize(new(after.Y - here.Y, here.X - after.X));
            grown[i] = here + (n1 + n2) * by / (1 + Flat.Dot(n1, n2));
        }
        return grown;
    }

    /// <summary>Where the camera is that looks down at it by this many radians, from behind its tail.</summary>
    public static Vector3 Eye(float down) => new Vector3(0, -MathF.Cos(down), MathF.Sin(down)) * Away;

    /// <summary>
    /// swing: radians that it points to the left of straight ahead, which is +y. down: radians that the camera looks down at it. flow: 0 to 1, how far each
    /// chevron has come to the place of the next. Returns the number of corners, three for each triangle, before they are turned by swing around z.
    /// </summary>
    public static int Make(Corner[] into, float swing, float down, float flow)
    {
        int count = 0;
        var turned = Matrix4x4.CreateRotationZ(swing);
        var eye = Eye(down);
        Top(into, ref count, Around, Faces, default, 1, Thick + Hull, Paint.Ink);
        for (int i = 0; i < Around.Length; i++) Wall(into, ref count, Around, i, Thick + Hull, Paint.Ink);
        // the sides that face the camera, the far ones first, in two shades by a light from the upper left
        var light = Vector3.Normalize(new Vector3(-.55f, -.35f, .75f));
        Span<(float Far, int Edge, bool Lit)> sides = stackalloc (float, int, bool)[Shape.Length];
        int seen = 0;
        for (int i = 0; i < Shape.Length; i++)
        {
            Flat a = Shape[i], b = Shape[(i + 1) % Shape.Length];
            var faces = Vector3.TransformNormal(Vector3.Normalize(new Vector3(b.Y - a.Y, a.X - b.X, 0)), turned);
            var middle = Vector3.Transform(new Vector3((a.X + b.X) / 2, (a.Y + b.Y) / 2, 0), turned);
            if (Vector3.Dot(faces, eye - middle) <= 0) continue;
            var side = (Vector3.Distance(eye, middle), i, Vector3.Dot(faces, light) > .1f);
            int at = seen++;
            for (; at > 0 && sides[at - 1].Far < side.Item1; at--) sides[at] = sides[at - 1];
            sides[at] = side;
        }
        for (int i = 0; i < seen; i++) Wall(into, ref count, Shape, sides[i].Edge, Thick, sides[i].Lit ? Paint.Side : Paint.Shade);
        Top(into, ref count, Shape, Faces, default, 1, Thick, Paint.Ink);
        Top(into, ref count, Edge, Faces, default, 1, Thick, Paint.White);
        Top(into, ref count, Inside, Faces, default, 1, Thick, Paint.Pink);
        // white chevrons on its shaft: each comes small at the tail and goes small under the head
        for (int k = 0; k < Chevrons; k++)
        {
            float along = (k + flow) / Chevrons, size = MathF.Min(1, MathF.Min(along, 1 - along) * 5);
            if (size > .05f) Top(into, ref count, Chevron, ChevronFaces, new(0, -.92f + along * 1.25f), .105f * size, Thick + .005f, Paint.White);
        }
        return count;
    }

    static void Top(Corner[] into, ref int count, Flat[] shape, int[] faces, Flat at, float size, float z, Paint paint)
    {
        foreach (int i in faces) into[count++] = new(new(at.X + shape[i].X * size, at.Y + shape[i].Y * size, z), paint);
    }

    static void Wall(Corner[] into, ref int count, Flat[] shape, int i, float z, Paint paint)
    {
        Flat a = shape[i], b = shape[(i + 1) % shape.Length];
        into[count++] = new(new(a.X, a.Y, z), paint); into[count++] = new(new(b.X, b.Y, z), paint); into[count++] = new(new(b.X, b.Y, -z), paint);
        into[count++] = new(new(a.X, a.Y, z), paint); into[count++] = new(new(b.X, b.Y, -z), paint); into[count++] = new(new(a.X, a.Y, -z), paint);
    }
}
