using System.Runtime.InteropServices;
using CarPhysics;
using Damage;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Flat3 = System.Numerics.Vector3;

namespace CityCelTest;

/// <summary>What a damaged car is drawn with: the model of its kind, cut so that it can bend, and its colors. All cars of the kind share it.</summary>
public sealed class BentCar
{
    public readonly CarBody Body;
    readonly SolidVertex[] _colors;                                     // of each triangle of the model
    readonly Line[] _lines;
    readonly (Color Light, Color Mid, Color Shade) _bare, _broken, _crack;

    public BentCar(string mesh, CarValues car, Palette palette)
    {
        using var r = new BinaryReader(File.OpenRead(mesh));
        int verts = r.ReadInt32(), indices = r.ReadInt32(), edges = r.ReadInt32();
        r.ReadBytes(24);
        var v = MemoryMarshal.Cast<byte, SolidVertex>(r.ReadBytes(verts * 32)).ToArray();
        var ix = MemoryMarshal.Cast<byte, int>(r.ReadBytes(indices * 4)).ToArray();
        var e = MemoryMarshal.Cast<byte, Edge>(r.ReadBytes(edges * 64)).ToArray();
        (_bare, _broken) = (palette["gray"], palette["black"]);
        _bare = (new(222, 228, 234), new(172, 180, 192), new(104, 112, 130));
        _crack = (new(236, 246, 248), new(226, 238, 242), new(170, 196, 206));

        static uint Rgb(Color c) => c.PackedValue & 0xffffff;
        var names = new Dictionary<uint, string>();
        foreach (var n in new[] { "bumper", "chrome", "taillight", "amber", "glass", "glassdark", "black", "tire", "arch", "yellow" }) names[Rgb(palette[n].Mid)] = n;
        var areas = new Dictionary<uint, float>();
        for (int i = 0; i < indices; i += 3)
        {
            uint c = Rgb(v[ix[i]].Mid);
            areas[c] = areas.GetValueOrDefault(c) + Vector3.Cross(v[ix[i + 1]].Position - v[ix[i]].Position, v[ix[i + 2]].Position - v[ix[i]].Position).Length();
        }
        uint paint = areas.Where(a => !names.ContainsKey(a.Key)).MaxBy(a => a.Value).Key;
        Stuff Of(in SolidVertex c)
        {
            if (c.Shade is { R: 255, G: 255, B: 255 }) return Stuff.Glint;
            if (Rgb(c.Mid) == paint) return Stuff.Paint;
            return names.GetValueOrDefault(Rgb(c.Mid)) switch
            {
                "bumper" => Stuff.Bumper, "chrome" => c.Normal.ToVector4().W > .1f ? Stuff.Lamp : Stuff.Metal, "taillight" or "amber" or "yellow" => Stuff.Lamp,
                "glass" or "glassdark" => Stuff.Glass, "black" or "tire" or "arch" => Stuff.Dark, _ => Stuff.Other,
            };
        }
        static Flat3 N(in SolidVertex c) { var n = c.Normal.ToVector4(); return new(n.X, n.Y, n.Z); }
        var faces = new Face[indices / 3];
        _colors = new SolidVertex[faces.Length];
        for (int t = 0; t < faces.Length; t++)
        {
            SolidVertex a = v[ix[t * 3]], b = v[ix[t * 3 + 1]], c = v[ix[t * 3 + 2]];
            _colors[t] = a;
            faces[t] = new(a.Position.ToNumerics(), b.Position.ToNumerics(), c.Position.ToNumerics(), N(a), N(b), N(c), a.Normal.ToVector4().W * .05f, Of(a), a.Mid.GetHashCode() * 31 + a.Light.GetHashCode());
        }
        var glints = v.Where(c => Of(c) == Stuff.Glint).Select(c => c.Position).ToHashSet();
        _lines = e.Where(l => !(glints.Contains(l.A) && glints.Contains(l.B))).Select(l => new Line(l.A.ToNumerics(), l.B.ToNumerics(), l.Always > .5f, l.Width, l.Size, l.Lift)).ToArray();
        Body = new(Form(car), faces, _lines);
    }

    static CarForm Form(CarValues c) => new(c.Length, c.Width, c.SideHeight + .04f, c.RoofHeight + .05f, c.AxlesAhead + c.Wheelbase / 2, c.AxlesAhead - c.Wheelbase / 2, c.Track / 2, c.WheelRadius, c.TireWidth + .08f,
        c.Length * .29f, c.Length * .5f - .10f, c.Width / 2 - .13f);

    /// <summary>What to draw for a car in this state.</summary>
    public (SolidVertex[] Corners, int Glints, Edge[] Edges) Draw(CarDamage car)
    {
        var b = Body;
        var solid = new List<SolidVertex>(b.Corners.Length + car.Marks.Count * 3);
        var glint = new List<SolidVertex>();
        for (int t = 0; t < b.Triangles; t++)
        {
            var c = _colors[b.Source[t]];
            bool dark = b.StuffOf[t] == Stuff.Dark && Of(c) || b.StuffOf[t] == Stuff.Lamp && car.Lamps.GetValueOrDefault(b.Piece[t]) >= 1;
            if (dark) (c.Light, c.Mid, c.Shade) = _broken;
            var to = b.StuffOf[t] == Stuff.Glint ? glint : solid;
            if (to == glint || !(car.Touched(b.Corners[t * 3]) || car.Touched(b.Corners[t * 3 + 1]) || car.Touched(b.Corners[t * 3 + 2])))
                for (int k = 0; k < 3; k++) to.Add(c with { Position = car.Now[b.Corners[t * 3 + k]], Normal = Pack(car.Normals[t * 3 + k], b.Lift[t]) });
            else Toned(t, c, Whole, b.Lift[t]);
        }
        foreach (var m in car.Marks)
        {
            if (!car.Shown(m)) continue;
            int t = m.Triangle;
            var c = _colors[b.Source[t]];
            if (m.Tone == Tone.Scraped) (c.Light, c.Mid) = (c.Shade, c.Shade);
            if (m.Tone == Tone.Scraped) c.Mid.A = 255;
            if (m.Tone is Tone.Bare or Tone.Broken or Tone.Crack) (c.Light, c.Mid, c.Shade) = m.Tone == Tone.Bare ? _bare : m.Tone == Tone.Crack ? _crack : _broken;
            Toned(t, c, [m.A, m.B, m.C], m.Lift);
        }
        int glints = glint.Count / 3;
        solid.AddRange(glint);

        var edges = new List<Edge>();
        var creases = Creases(car);
        int at = -1;
        foreach (var e in b.Edges)
        {
            at++;
            bool moved = car.Touched(e.A) || car.Touched(e.B);
            if (e.Line < 0 && !moved) continue;
            var n0 = car.Faces[e.Left];
            var n1 = e.Right < 0 ? n0 : car.Faces[e.Right];
            float bend = Flat3.Dot(n0, n1);
            var line = e.Line < 0 ? new Line(default, default, false, 2, .5f, b.Lift[e.Left]) : _lines[e.Line];
            if (e.Line < 0)
            {
                if (e.Right < 0 || b.StuffOf[e.Left] is Stuff.Glint or Stuff.Dark || bend > .9994f) continue;
            }
            bool always = e.Line >= 0 && line.Always || creases[at];
            if (!always)
            {
                if (bend > .99996f || e.Right < 0) continue;
                if (Flat3.Dot(Middle(e.Right) - car.Now[e.A], n0) > 1e-4f) continue;          // a concave edge is never a silhouette
            }
            edges.Add(new(car.Now[e.A], car.Now[e.B], n0, n1, always ? 1 : 0, line.Width, line.Size, line.Lift));
        }
        edges.Sort((x, y) => y.Size.CompareTo(x.Size));
        return (solid.ToArray(), glints, edges.ToArray());

        bool Of(in SolidVertex c) => c.Mid.PackedValue != _broken.Mid.PackedValue && b.PartOf[0] == Part.Body && (c.Mid.R > 100);        // the room of the engine

        // A dent is painted in, because in the shade the sun doesn't show it: what now faces further down is darker, and what faces further up is lighter.
        // The border runs through the triangles, so it is as smooth as every other shade.
        void Toned(int t, SolidVertex c, ReadOnlySpan<Vector2> corners, float lift)
        {
            Flat3 p = car.Now[b.Corners[t * 3]], q = car.Now[b.Corners[t * 3 + 1]] - p, r = car.Now[b.Corners[t * 3 + 2]] - p;
            float up = lift - b.Lift[t];
            Flat3 n = car.Normals[t * 3], nq = car.Normals[t * 3 + 1] - n, nr = car.Normals[t * 3 + 2] - n;
            float g = Turned(t * 3), gq = Turned(t * 3 + 1) - g, gr = Turned(t * 3 + 2) - g;
            Span<Vector2> left = stackalloc Vector2[8], cut = stackalloc Vector2[8];
            corners.CopyTo(left);
            int count = corners.Length;
            count = Part(left, cut, count, -DentDark, -1, Darker(c));
            count = Part(left, cut, count, DentLight, 1, Lighter(c));
            Put(left[..count], c);

            // draws what is beyond, and leaves the rest
            int Part(Span<Vector2> left, Span<Vector2> cut, int count, float at, int side, in SolidVertex color)
            {
                Span<Vector2> beyond = stackalloc Vector2[8];
                int kept = 0, off = 0;
                for (int k = 0; k < count; k++)
                {
                    Vector2 a = left[k], z = left[(k + 1) % count];
                    float x = (g + gq * a.X + gr * a.Y - at) * side, y = (g + gq * z.X + gr * z.Y - at) * side;
                    if (x > 0) beyond[off++] = a; else cut[kept++] = a;
                    if (x > 0 == y > 0) continue;
                    var m = Vector2.Lerp(a, z, x / (x - y));
                    (beyond[off++], cut[kept++]) = (m, m);
                }
                Put(beyond[..off], color);
                cut[..kept].CopyTo(left);
                return kept;
            }

            void Put(ReadOnlySpan<Vector2> flat, in SolidVertex color)
            {
                for (int k = 1; k + 1 < flat.Length; k++)
                {
                    One(flat[0], color); One(flat[k], color); One(flat[k + 1], color);
                }
            }

            void One(Vector2 s, in SolidVertex color)
            {
                var way = n + nq * s.X + nr * s.Y;
                solid.Add(color with { Position = p + q * s.X + r * s.Y + (up == 0 ? default : Flat3.Normalize(way) * up), Normal = Pack(way, lift) });
            }
        }

        float Turned(int corner) => Flat3.Dot(car.Normals[corner] - b.Normals[corner], Painter);

        Flat3 Middle(int t) => (car.Now[b.Corners[t * 3]] + car.Now[b.Corners[t * 3 + 1]] + car.Now[b.Corners[t * 3 + 2]]) / 3;
    }

    const float DentDark = .17f, DentLight = .20f;
    /// <summary>Where the light of the painted dents comes from, seen from the car.</summary>
    static readonly Flat3 Painter = Flat3.Normalize(new(-.45f, .15f, .9f));
    static readonly Vector2[] Whole = [new(0, 0), new(1, 0), new(0, 1)];

    static SolidVertex Darker(SolidVertex c)
    {
        (c.Light, c.Mid, c.Shade) = (Color.Lerp(c.Light, c.Mid, .8f), Color.Lerp(c.Mid, c.Shade, .6f), Color.Lerp(c.Shade, new Color(26, 16, 40), .36f));
        (c.Light.A, c.Mid.A, c.Shade.A) = (255, 255, 255);
        return c;
    }

    static SolidVertex Lighter(SolidVertex c)
    {
        (c.Mid, c.Shade) = (Color.Lerp(c.Mid, c.Light, .5f), Color.Lerp(c.Shade, c.Mid, .5f));
        (c.Light.A, c.Mid.A, c.Shade.A) = (255, 255, 255);
        return c;
    }

    /// <summary>The edges that a dent has bent sharply, where enough of them make one long line.</summary>
    bool[] Creases(CarDamage car)
    {
        const float sharp = .72f, shortest = .36f;                    // cosine, m
        var b = Body;
        var sharpOnes = new bool[b.Edges.Length];
        var parent = new Dictionary<int, int>();
        var length = new Dictionary<int, float>();
        int Root(int a) { while (parent.TryGetValue(a, out int up) && up != a) a = up; return a; }
        for (int i = 0; i < b.Edges.Length; i++)
        {
            var e = b.Edges[i];
            if (e.Right < 0 || b.StuffOf[e.Left] is not (Stuff.Paint or Stuff.Bumper) || !(car.Touched(e.A) || car.Touched(e.B))) continue;
            if (Flat3.Dot(car.Faces[e.Left], car.Faces[e.Right]) > sharp || Flat3.Dot(b.FaceNormals[e.Left], b.FaceNormals[e.Right]) < .9f) continue;
            sharpOnes[i] = true;
            int x = Root(e.A), y = Root(e.B);
            parent[x] = y;
            parent.TryAdd(y, y);
        }
        for (int i = 0; i < b.Edges.Length; i++)
            if (sharpOnes[i]) { int r = Root(b.Edges[i].A); length[r] = length.GetValueOrDefault(r) + Flat3.Distance(car.Now[b.Edges[i].A], car.Now[b.Edges[i].B]); }
        for (int i = 0; i < b.Edges.Length; i++) sharpOnes[i] &= !sharpOnes[i] || length[Root(b.Edges[i].A)] >= shortest;
        return sharpOnes;
    }

    static NormalizedShort4 Pack(Flat3 n, float lift) => new(new Vector4(n.X, n.Y, n.Z, lift / .05f));

    public CelModel Model(ToGraphics? graphics, CarDamage car)
    {
        var (corners, glints, edges) = Draw(car);
        return CelModel.Bent(graphics, corners, glints, edges);
    }
}
