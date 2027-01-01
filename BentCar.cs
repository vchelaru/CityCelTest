using CarPhysics;
using Damage;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Graphics.PackedVector;
using Flat3 = System.Numerics.Vector3;

namespace CityCelTest;

/// <summary>The colors of a painted car. Roof: of its cabin, from the windows up, or null when it is as the body. The models have slot 1 for the one and 2 for the other, see kit.coat.</summary>
public readonly record struct Coat((Color Light, Color Mid, Color Shade) Body, (Color Light, Color Mid, Color Shade)? Roof = null)
{
    public static implicit operator Coat((Color, Color, Color) all) => new(all);
    public (Color Light, Color Mid, Color Shade) Of(int slot) => slot == 2 ? Roof ?? Body : Body;
}

/// <summary>What a damaged car is drawn with: the model of its kind, cut so that it can bend, and its colors. All cars of the kind share it.</summary>
public sealed class BentCar
{
    public readonly CarBody Body;
    readonly SolidVertex[] _colors;                                     // of each triangle of the model
    readonly string[] _materials;                                       // of each triangle, too
    readonly Line[] _lines;
    readonly MeshFile _wheel, _bareWheel;
    (Color Light, Color Mid, Color Shade) _bare, _broken, _crack, _primer;
    Color _blinker, _blinkerMiddle;
    readonly Dictionary<int, int> _paneOf = [];                         // for the reflections, by their piece: which pane they are on

    /// <summary>The car that is driven. extras: the models of what is on it. In a browser as coarse as the others, because the thread that draws works it out.</summary>
    public BentCar(string mesh, CarValues car, Palette palette, params string[] extras) : this(mesh, car, palette, CityGen.Beside.Alone, extras) { }

    internal BentCar(string mesh, CarValues car, Palette palette, bool coarse, params string[] extras) : this(mesh, Form(car), palette, coarse ? CarBody.Coarse : CarBody.Fine, true, car.Wheel, extras) => _pipes = Enumerable.Range(0, car.ExhaustRight.Length).Select(car.Exhaust).ToArray();

    readonly Flat3[] _pipes = [];
    /// <summary>The ends of its pipes, bent as they are.</summary>
    public Effects.Outlet[] Outlets(CarDamage car) => Array.ConvertAll(_pipes, p => { var (at, way) = car.End(p, _pipes.Where(o => o != p).Select(o => Flat3.Distance(o, p) / 2).Append(.1f).Min()); return new Effects.Outlet(at, way); });

    /// <summary>One of the other cars.</summary>
    public BentCar(string mesh, Traffic.CarKind car, Palette palette) : this(mesh, Form(car), palette, CarBody.Coarse, false, car.Wheel) { }

    /// <summary>The color of the paint of a model, in the sun and in the shade.</summary>
    internal static (uint Light, uint Shade) PaintOf(string mesh, Palette palette)
    {
        var file = new MeshFile(mesh, palette);
        var c = file.Corners[Array.IndexOf(file.Of, Array.IndexOf(StuffOf(file, true), Stuff.Paint))];
        return (c.Light.PackedValue, c.Shade.PackedValue);
    }

    /// <summary>What each material of a model is.</summary>
    static Stuff[] StuffOf(MeshFile file, bool fogLamps)
    {
        var (v, ix) = (file.Corners, file.Index);
        var stuff = Array.ConvertAll(file.Materials, m => m switch
        {
            "glint" or "turning" => Stuff.Glint, "bumper" => Stuff.Bumper, "chrome" => Stuff.Metal, "headlamp" or "taillamp" or "amber" => Stuff.Lamp,
            "yellow" => fogLamps ? Stuff.Lamp : Stuff.Other,                    // on the truck it is its plate and a box
            "glass" or "glassdark" => Stuff.Glass, "black" or "tire" or "arch" => Stuff.Dark, _ => Stuff.Other,
        });
        for (int m = file.Own; m < stuff.Length; m++) stuff[m] = Stuff.Load;
        // the paint is what most of the car has, of what is nothing else
        var areas = new float[stuff.Length];
        for (int i = 0; i < ix.Length; i += 3)
            areas[file.Of[ix[i]]] += Vector3.Cross(v[ix[i + 1]].Position - v[ix[i]].Position, v[ix[i + 2]].Position - v[ix[i]].Position).Length();
        // a body and a roof of the same paint are two materials here, because they have two slots
        var paint = Enumerable.Range(0, stuff.Length).Where(m => stuff[m] == Stuff.Other || m < file.Own && file.Materials[m] == "yellow").GroupBy(m => file.Materials[m]).MaxBy(g => g.Sum(m => areas[m]))!;
        foreach (int m in paint) stuff[m] = Stuff.Paint;
        return stuff;
    }

    BentCar(string mesh, CarForm form, Palette palette, float cell, bool fogLamps, string wheel, params string[] extras)
    {
        (_wheel, _bareWheel) = (new MeshFile(CityFiles.Model(wheel), palette), Bare(CityFiles.Model(wheel), palette));
        var file = new MeshFile(mesh, palette, extras);
        var (v, ix, e) = (file.Corners, file.Index, file.Edges);
        NightPaint.Tag(Path.GetFileNameWithoutExtension(mesh), file);              // its lamps shine at night, until they break

        var stuff = StuffOf(file, fogLamps);
        static Flat3 N(in SolidVertex c) { var n = c.Normal.ToVector4(); return new(n.X, n.Y, n.Z); }
        var faces = new Face[ix.Length / 3];
        (_colors, _materials) = (new SolidVertex[faces.Length], new string[faces.Length]);
        for (int t = 0; t < faces.Length; t++)
        {
            SolidVertex a = v[ix[t * 3]], b = v[ix[t * 3 + 1]], c = v[ix[t * 3 + 2]];
            (_colors[t], _materials[t]) = (a, file.Materials[file.Of[ix[t * 3]]]);
            faces[t] = new(a.Position.ToNumerics(), b.Position.ToNumerics(), c.Position.ToNumerics(), N(a), N(b), N(c), a.Normal.ToVector4().W * .05f, stuff[file.Of[ix[t * 3]]], file.Of[ix[t * 3]]);
        }
        var glints = v.Where(c => Palette.IsReflection(c)).Select(c => c.Position).ToHashSet();
        _lines = e.Where(l => !(glints.Contains(l.A) && glints.Contains(l.B))).Select(l => new Line(l.A.ToNumerics(), l.B.ToNumerics(), l.Always > .5f, l.Width, l.Size, l.Lift)).ToArray();
        Body = new(form, faces, _lines, cell);
        var middles = Enumerable.Range(0, Body.Triangles).Where(t => Body.StuffOf[t] is Stuff.Glass or Stuff.Glint).GroupBy(t => (Body.Piece[t], Body.StuffOf[t]))
            .Select(g => (g.Key, At: g.Aggregate(Flat3.Zero, (s, t) => s + Body.Rest[Body.Corners[t * 3]]) / g.Count())).ToArray();
        foreach (var (key, at) in middles.Where(m => m.Key.Item2 == Stuff.Glint))
            if (middles.Where(m => m.Key.Item2 == Stuff.Glass).OrderBy(m => Flat3.Distance(m.At, at)).Select(m => (int?)m.Key.Item1).FirstOrDefault() is { } pane) _paneOf[key.Item1] = pane;
        Paint(palette);
    }

    /// <summary>In the colors that materials.txt has now.</summary>
    internal void Paint(Palette palette)
    {
        (_bare, _broken, _crack, _primer, _blinker) = (palette["bare_metal"], palette["black"], palette["cracked_glass"], palette["primer"], palette["blinker"].Light);
        _blinkerMiddle = palette["blinker_middle"].Light;
        for (int t = 0; t < _colors.Length; t++)
        {
            ref var c = ref _colors[t];
            var (light, mid, shade) = palette[_materials[t]];
            (light.A, mid.A, shade.A) = (c.Light.A, c.Mid.A, c.Shade.A);          // what shines, and the paint of a copy
            (c.Light, c.Mid, c.Shade) = (light, mid, shade);
        }
    }

    /// <summary>Of its paint, in the sun and in the shade.</summary>
    internal (uint Light, uint Shade) PaintColor()
    {
        var c = _colors[Body.Source[Array.IndexOf(Body.StuffOf, Stuff.Paint)]];
        return (c.Light.PackedValue, c.Shade.PackedValue);
    }

    static CarForm Form(CarValues c) => new(c.Length, c.Width, c.SideHeight + .04f, c.RoofHeight + .05f, c.AxlesAhead + c.Wheelbase / 2, c.AxlesAhead - c.Wheelbase / 2, c.Track / 2, c.WheelRadius, c.TireWidth + .08f,
        c.Length * .29f, c.Length * .5f - .10f, c.Width / 2 - .13f);

    static CarForm Form(Traffic.CarKind c)
    {
        bool truck = c.Model == "truckbody";                             // its cab begins at the nose, and it has no hood
        float belt = truck ? 1.05f : .92f;
        if (c.Wide) return new(c.Length, 2 * c.Half, 1.16f, 2.95f, c.Front, c.Rear, c.Track, c.Radius, .27f, 9, 9, c.Half - .13f);
        return new(c.Length, 2 * c.Half, belt, truck ? 1.77f : 1.55f, c.Front, c.Rear, c.Track, Traffic.CarKind.WheelRadius, .21f, truck ? 9 : c.Length * .29f, truck ? 9 : c.Length * .5f - .10f, c.Half - .13f);
    }

    /// <summary>What to draw for a car in this state. paint: its own color, or null for that of the model. piece: only this one, which has fallen off.</summary>
    public (SolidVertex[] Corners, int Glints, Edge[] Edges) Draw(CarDamage car, Coat? paint = null, int? piece = null)
    {
        bool Gone(int triangle) => piece is { } only ? car.PieceOf(triangle) != only : car.Gone(triangle);
        bool Broken(int triangle) => Body.StuffOf[triangle] == Stuff.Lamp && car.Lamps.GetValueOrDefault(Body.Piece[triangle]) >= 1;
        // the model has the number of a slot in its alpha, for which every copy has a color. Shades of that color need the color itself
        SolidVertex Own(int triangle)
        {
            var c = _colors[Body.Source[triangle]];
            if (paint is { } coat && c.Mid.A is >= 1 and <= 3) (c.Light, c.Mid, c.Shade) = coat.Of(c.Mid.A);
            if (Broken(triangle) || car.Wreck && Body.StuffOf[triangle] == Stuff.Lamp) c.Shade.A = _broken.Shade.A;      // it doesn't shine at night, nor do the scratches on it
            return c;
        }

        var b = Body;
        var solid = new List<SolidVertex>(b.Corners.Length + car.Marks.Count * 3);
        var glint = new List<SolidVertex>();
        for (int t = 0; t < b.Triangles; t++)
        {
            if (Gone(t)) continue;
            var c = Own(t);
            if (b.StuffOf[t] == Stuff.Engine && !car.Open || b.StuffOf[t] == Stuff.Glint && _paneOf.TryGetValue(b.Piece[t], out int pane) && car.Cracked.Contains(pane)) continue;
            bool dark = b.StuffOf[t] == Stuff.Engine || Broken(t);
            if (dark) (c.Light, c.Mid, c.Shade) = _broken;
            var to = b.StuffOf[t] == Stuff.Glint ? glint : solid;
            if (to == glint || b.StuffOf[t] != Stuff.Engine && !(car.Touched(b.Corners[t * 3]) || car.Touched(b.Corners[t * 3 + 1]) || car.Touched(b.Corners[t * 3 + 2])))
                for (int k = 0; k < 3; k++) to.Add(c with { Position = car.Now[b.Corners[t * 3 + k]], Normal = Pack(car.Normals[t * 3 + k], b.Lift[t]) });
            else if (b.StuffOf[t] == Stuff.Engine)                                // a little behind the hood, which it touches at the hinge
                for (int k = 0; k < 3; k++) solid.Add(c with { Position = car.Now[b.Corners[t * 3 + k]], Normal = Pack(car.Normals[t * 3 + k], -.03f) });
            else Toned(t, c, Whole, b.Lift[t]);
            if ((piece is { } own && !CarDamage.IsBox(own) || car.Open && b.PartOf[b.Corners[t * 3]] == Damage.Part.Hood) && b.Lift[t] == 0)                    // its lower side, or the back of what fell off
                for (int k = 2; k >= 0; k--) solid.Add(c with { Position = car.Now[b.Corners[t * 3 + k]], Normal = Pack(-car.Normals[t * 3 + k], 0), Light = _broken.Light, Mid = _broken.Mid, Shade = _broken.Shade });
        }
        foreach (var m in car.Marks)
        {
            int t = m.Triangle;
            if (Gone(t)) continue;
            var c = Own(t);
            if (m.Tone == Tone.Primer) (c.Light, c.Mid, c.Shade) = b.StuffOf[t] == Stuff.Paint ? _primer : (c.Mid, c.Shade, Color.Lerp(c.Shade, _broken.Shade, .4f));
            if (m.Tone is Tone.Bare or Tone.Crack) (c.Light, c.Mid, c.Shade) = m.Tone == Tone.Bare ? _bare : _crack;
            Toned(t, c, [m.A, m.B, m.C], m.Lift);
        }
        int glints = glint.Count / 3;
        solid.AddRange(glint);

        var edges = new List<Edge>();
        var creases = Creases(car);
        int at = -1;
        foreach (var each in b.Edges)
        {
            at++;
            var e = each;
            bool off = Gone(e.Left), offRight = e.Right >= 0 && Gone(e.Right);
            if (off && (e.Right < 0 || offRight)) continue;
            if (off) e = e with { Left = e.Right, Right = -1 };
            if (offRight) e = e with { Right = -1 };
            off |= offRight;                                                // it broke off here
            var n0 = car.Faces[e.Left];
            var n1 = e.Right < 0 ? n0 : car.Faces[e.Right];
            float bend = Flat3.Dot(n0, n1);
            var line = e.Line < 0 ? new Line(default, default, false, 0, .5f, b.Lift[e.Left]) : _lines[e.Line];
            bool rim = off || car.Open && e.Right < 0 && b.PartOf[e.A] == Damage.Part.Hood && b.Lift[e.Left] == 0;
            if (e.Line < 0 && !rim)
            {
                if (e.Right < 0 || b.StuffOf[e.Left] is Stuff.Glint or Stuff.Dark) continue;
                if (b.Lift[e.Left] > 0 && !creases[at]) continue;           // painted on: the outline is that of what it lies on
            }
            bool always = e.Line >= 0 && line.Always || creases[at] || rim;
            if (!always)
            {
                if (bend > .99996f || e.Right < 0 || b.StuffOf[e.Left] == Stuff.Engine || b.StuffOf[e.Right] == Stuff.Engine) continue;
                if (Flat3.Dot(Middle(e.Right) - car.Now[e.A], n0) > 1e-4f) continue;          // a concave edge is never a silhouette
            }
            edges.Add(new(car.Now[e.A], car.Now[e.B], n0, n1, always ? 1 : 0, line.Width, line.Size, line.Lift));
        }
        edges.Sort((x, y) => y.Size.CompareTo(x.Size));
        return (solid.ToArray(), glints, edges.ToArray());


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

    /// <summary>The edges that a dent has bent sharply, where enough of them make one long line. Only the longest lines.</summary>
    bool[] Creases(CarDamage car)
    {
        const float sharp = .76f, shortest = .30f;                    // cosine, m
        int most = Math.Min(3 + 2 * car.Events.Count, 14);
        var b = Body;
        var found = new bool[b.Edges.Length];
        var parent = new Dictionary<int, int>();
        int Root(int a) { while (parent.TryGetValue(a, out int up) && up != a) a = up; return a; }
        for (int i = 0; i < b.Edges.Length; i++)
        {
            var e = b.Edges[i];
            if (e.Right < 0 || b.StuffOf[e.Left] is not (Stuff.Paint or Stuff.Bumper) || !b.Large.Contains(b.Piece[e.Left]) || b.Rest[e.A].Z > b.Form.Belt + .05f || !(car.Touched(e.A) || car.Touched(e.B))) continue;
            if (Flat3.Dot(car.Faces[e.Left], car.Faces[e.Right]) > sharp || Flat3.Dot(b.FaceNormals[e.Left], b.FaceNormals[e.Right]) < .9f) continue;
            found[i] = true;
            int x = Root(e.A), y = Root(e.B);
            parent[x] = y;
            parent.TryAdd(y, y);
        }
        var around = new Dictionary<int, (Flat3 Low, Flat3 High)>();
        for (int i = 0; i < b.Edges.Length; i++)
        {
            if (!found[i]) continue;
            int r = Root(b.Edges[i].A);
            Flat3 x = car.Now[b.Edges[i].A], y = car.Now[b.Edges[i].B];
            around[r] = around.TryGetValue(r, out var box) ? (Flat3.Min(box.Low, Flat3.Min(x, y)), Flat3.Max(box.High, Flat3.Max(x, y))) : (Flat3.Min(x, y), Flat3.Max(x, y));
        }
        var kept = around.Select(a => (a.Key, Long: Flat3.Distance(a.Value.Low, a.Value.High))).Where(a => a.Long >= shortest).OrderByDescending(a => a.Long).Take(most).Select(a => a.Key).ToHashSet();
        for (int i = 0; i < b.Edges.Length; i++) found[i] = found[i] && kept.Contains(Root(b.Edges[i].A));
        return found;
    }

    /// <summary>The wheel without its cap.</summary>
    public static CelModel BareWheel(ToGraphics graphics, string mesh, Palette palette)
    {
        var file = Bare(mesh, palette);
        return new(graphics, file.Corners, file.Index, file.Edges);
    }

    static MeshFile Bare(string mesh, Palette palette)
    {
        var file = new MeshFile(mesh, palette);
        for (int i = 0; i < file.Corners.Length; i++)
        {
            ref var c = ref file.Corners[i];
            string own = file.Materials[file.Of[i]];
            if (own is "hub" or "chrome" or "trim" or "bumper") (c.Light, c.Mid, c.Shade) = palette[own == "bumper" ? "black" : "bumper"];
        }
        return file;
    }

    /// <summary>A whole wheel without its cap, as Piece.</summary>
    public (CelModel Model, Flat3 At, Flat3 Size) Wheel(ToGraphics graphics, int wheel)
    {
        var f = Body.Form;
        var box = BoundingBox.CreateFromPoints(_bareWheel.Corners.Select(c => c.Position));
        var at = new Vector3(0, 0, box.Min.Z);
        var corners = Array.ConvertAll(_bareWheel.Corners, c => c with { Position = c.Position - at });
        var edges = Array.ConvertAll(_bareWheel.Edges, e => e with { A = e.A - at, B = e.B - at });
        return (new(graphics, corners, _bareWheel.Index, edges), new(wheel < 2 ? f.FrontAxle : f.RearAxle, wheel % 2 == 0 ? f.WheelSide : -f.WheelSide, f.WheelRadius + at.Z), (box.Max - box.Min).ToNumerics());
    }

    /// <summary>The cap of a wheel, as Piece. It is as flat as it was made: what tears it off is the wheel that leans.</summary>
    public (CelModel Model, Flat3 At, Flat3 Size) Cap(ToGraphics? graphics, int wheel)
    {
        float side = wheel % 2 == 0 ? 1 : -1;
        var tire = _wheel.Are("tyre", "tire");
        List<SolidVertex> corners = [];
        for (int i = 0; i < _wheel.Index.Length; i += 3)
        {
            var three = new[] { _wheel.Index[i], _wheel.Index[i + 1], _wheel.Index[i + 2] };
            if (tire[_wheel.Of[three[0]]] || three.Any(c => _wheel.Corners[c].Position.Y * side < .05f)) continue;
            foreach (int c in three) corners.Add(_wheel.Corners[c]);
            foreach (int c in three.Reverse()) corners.Add(_wheel.Corners[c] with { Normal = Pack(new(0, -side, 0), 0), Light = _broken.Light, Mid = _broken.Mid, Shade = _broken.Shade });
        }
        var box = BoundingBox.CreateFromPoints(corners.Select(c => c.Position));
        var edges = _wheel.Edges.Where(e => box.Contains(e.A) != ContainmentType.Disjoint && box.Contains(e.B) != ContainmentType.Disjoint).ToArray();
        var at = new Vector3(0, (box.Min.Y + box.Max.Y) / 2, box.Min.Z);
        var all = corners.Select(c => c with { Position = c.Position - at }).ToArray();
        for (int i = 0; i < edges.Length; i++) edges[i] = edges[i] with { A = edges[i].A - at, B = edges[i].B - at };
        var f = Body.Form;
        return (CelModel.Bent(graphics, all, 0, edges), new(wheel < 2 ? f.FrontAxle : f.RearAxle, side * f.WheelSide + at.Y, f.WheelRadius + at.Z), (box.Max - box.Min).ToNumerics());
    }

    static NormalizedShort4 Pack(Flat3 n, float lift) => new(new Vector4(n.X, n.Y, n.Z, lift / .05f));

    /// <summary>
    /// A piece that has fallen off, as a thing of its own that stands on the ground, the middle of its lower side at 0,0,0. At: where that was on the car. Size: of the box around it.
    /// </summary>
    public (CelModel Model, Flat3 At, Flat3 Size) Piece(ToGraphics? graphics, CarDamage car, Coat? paint, int piece)
    {
        var (corners, glints, edges) = Draw(car, paint, piece);
        var box = BoundingBox.CreateFromPoints(corners.Select(c => c.Position));
        var at = new Vector3((box.Min.X + box.Max.X) / 2, (box.Min.Y + box.Max.Y) / 2, box.Min.Z);
        for (int i = 0; i < corners.Length; i++) corners[i].Position -= at;
        for (int i = 0; i < edges.Length; i++) edges[i] = edges[i] with { A = edges[i].A - at, B = edges[i].B - at };
        return (CelModel.Bent(graphics, corners, glints, edges), at.ToNumerics(), (box.Max - box.Min).ToNumerics());
    }

    /// <summary>
    /// The headlamps that throw no light any more: 1 the left one, 2 the right one, 3 both. One is out when all of its glass on that side is broken, as the hits left it in
    /// CarDamage.Lamps, or has fallen off with its part. Those of a wreck are all out.
    /// </summary>
    public int HeadlampsOut(CarDamage car)
    {
        if (car.Wreck) return 3;
        int left = 0, right = 0, leftOut = 0, rightOut = 0;
        for (int t = 0; t < Body.Triangles; t++)
        {
            if (_materials[Body.Source[t]] != "headlamp") continue;
            bool isOut = car.Gone(t) || car.Lamps.GetValueOrDefault(Body.Piece[t]) >= 1;
            if (Body.Rest[Body.Corners[t * 3]].Y > 0) { left++; if (isOut) leftOut++; }
            else { right++; if (isOut) rightOut++; }
        }
        return (left > 0 && leftOut == left ? 1 : 0) | (right > 0 && rightOut == right ? 2 : 0);
    }

    /// <summary>
    /// Its tail lamps that still work, as they shine while it brakes. Null when none does. As in a blinker, the middle of each is brighter, or at night,
    /// when the tail lamps are on all the time, braking would hardly show.
    /// </summary>
    internal CelModel? Brakes(ToGraphics? graphics, CarDamage car)
    {
        Color lit = new(255, 64, 44), bright = new(255, 168, 128);
        var corners = new List<SolidVertex>();
        foreach (var lamp in Enumerable.Range(0, Body.Triangles).Where(t => _materials[Body.Source[t]] == "taillamp" && !car.Gone(t) && car.Lamps.GetValueOrDefault(Body.Piece[t]) < 1).GroupBy(t => Body.Piece[t]))
        {
            int first = corners.Count;
            foreach (int t in lamp)
                for (int k = 0; k < 3; k++) corners.Add(new() { Position = car.Now[Body.Corners[t * 3 + k]] + car.Normals[t * 3 + k] * .004f, Normal = Pack(car.Normals[t * 3 + k], Body.Lift[t] + .015f), Light = lit, Mid = lit, Shade = lit });
            // what of it faces backward once more at 0.6 of its size, a little behind it
            int count = corners.Count - first;
            var middle = Vector3.Zero;
            for (int i = first; i < first + count; i++) middle += corners[i].Position / count;
            for (int i = first; i < first + count; i += 3)
            {
                if (corners[i].Normal.ToVector4().X > -.5f) continue;
                for (int k = i; k < i + 3; k++)
                {
                    var (n, at) = (corners[k].Normal.ToVector4(), corners[k].Position);
                    corners.Add(corners[k] with { Position = new Vector3(at.X - .004f, middle.Y + (at.Y - middle.Y) * .6f, middle.Z + (at.Z - middle.Z) * .6f), Normal = Pack(new Flat3(n.X, n.Y, n.Z), n.W * .05f + .01f), Light = bright, Mid = bright, Shade = bright });
                }
            }
        }
        return corners.Count == 0 ? null : new(graphics, corners.ToArray(), [.. Enumerable.Range(0, corners.Count)], []);
    }

    /// <summary>
    /// The lamps that blink on one side, 1 left and -1 right, and still work, as they are lit. At the nose and at the tail it is what is amber there, and where a car has no amber,
    /// the outer half of its headlamp or its tail lamp. As on the cars of the traffic, the middle of a lit lamp is brighter
    /// than a lamp at rest, so that it is the one that looks lit by day too. Null when none works.
    /// </summary>
    internal CelModel? Signal(ToGraphics? graphics, CarDamage car, int side)
    {
        var corners = new List<SolidVertex>();
        float ends = Body.Rest.Max(r => MathF.Abs(r.X)) * .6f;                // further out than this is the nose or the tail, and not a light on the roof
        Span<(Flat3 At, Flat3 Normal, float In)> all = stackalloc (Flat3, Flat3, float)[3], cut = stackalloc (Flat3, Flat3, float)[4];
        for (int end = -1; end < 2; end += 2)
        {
            int[] Of(string material) => [.. Enumerable.Range(0, Body.Triangles).Where(t => _materials[Body.Source[t]] == material && Body.Rest[Body.Corners[t * 3]] is var r && r.Y * side > 0 && r.X * end > ends)];
            var lamp = Of("amber");
            float from = 0;                                                     // to the side: what lights up begins here
            if (lamp.Length == 0)
            {
                lamp = Of(end > 0 ? "headlamp" : "taillamp");
                if (lamp.Length == 0) continue;
                var across = lamp.SelectMany(t => Enumerable.Range(0, 3).Select(k => MathF.Abs(Body.Rest[Body.Corners[t * 3 + k]].Y))).ToArray();
                from = (across.Min() + across.Max()) / 2;
            }
            int first = corners.Count;
            foreach (int t in lamp)
            {
                if (car.Gone(t) || car.Lamps.GetValueOrDefault(Body.Piece[t]) >= 1) continue;
                for (int k = 0; k < 3; k++) all[k] = (car.Now[Body.Corners[t * 3 + k]], car.Normals[t * 3 + k], MathF.Abs(Body.Rest[Body.Corners[t * 3 + k]].Y) - from);
                // what of the triangle is outside of the line
                int count = 0;
                for (int k = 0; k < 3; k++)
                {
                    var (a, b) = (all[k], all[(k + 1) % 3]);
                    if (a.In >= 0) cut[count++] = a;
                    if (a.In >= 0 != b.In >= 0 && a.In / (a.In - b.In) is var share) cut[count++] = (Flat3.Lerp(a.At, b.At, share), Flat3.Normalize(Flat3.Lerp(a.Normal, b.Normal, share)), 0);
                }
                for (int k = 1; k + 1 < count; k++)
                    foreach (var (at, normal, _) in (ReadOnlySpan<(Flat3, Flat3, float)>)[cut[0], cut[k], cut[k + 1]])
                        corners.Add(new() { Position = at + normal * .004f, Normal = Pack(normal, Body.Lift[t] + .015f), Light = _blinker, Mid = _blinker, Shade = _blinker });
            }
            // the same shape once more at 0.6 of its size, a little before it
            int count0 = corners.Count - first;
            if (count0 == 0) continue;
            var middle = Vector3.Zero;
            for (int i = first; i < first + count0; i++) middle += corners[i].Position / count0;
            for (int i = first; i < first + count0; i++)
            {
                var n = corners[i].Normal.ToVector4();
                var at = corners[i].Position;                                   // smaller across and upward only, or it would lie inside the lamp
                corners.Add(corners[i] with { Position = new Vector3(at.X + end * .004f, middle.Y + (at.Y - middle.Y) * .6f, middle.Z + (at.Z - middle.Z) * .6f), Normal = Pack(new Flat3(n.X, n.Y, n.Z), n.W * .05f + .01f), Light = _blinkerMiddle, Mid = _blinkerMiddle, Shade = _blinkerMiddle });
            }
        }
        return corners.Count == 0 ? null : new(graphics, corners.ToArray(), [.. Enumerable.Range(0, corners.Count)], []);
    }

    public CelModel Model(ToGraphics? graphics, CarDamage car, Coat? paint = null) => ModelSteps(graphics, car, paint).Last()!;

    /// <summary>In short steps, see Beside. The last one gives the model.</summary>
    public IEnumerable<CelModel?> ModelSteps(ToGraphics? graphics, CarDamage car, Coat? paint = null)
    {
        var (corners, glints, edges) = Draw(car, paint);
        yield return null;
        yield return CelModel.Bent(graphics, corners, glints, edges);
    }
}
