using System.Numerics;
using System.Runtime.CompilerServices;
using CityCelTest;
using Microsoft.Xna.Framework;
using Matrix = Microsoft.Xna.Framework.Matrix;
using Vector2 = Microsoft.Xna.Framework.Vector2;
using Vector3 = Microsoft.Xna.Framework.Vector3;
using Vector4 = Microsoft.Xna.Framework.Vector4;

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

/// <summary>Culling as it was.</summary>
sealed class PlainCulling
{
    /// <summary>The copies to draw, so many of them. Which belong to a batch: ViewStart, ViewCount, ShadowStart and ShadowCount there.</summary>
    public Copy[] Places { get; private set; } = [];
    public int Count { get; private set; }
    /// <summary>The closest surface in the picture, in meters ahead.</summary>
    public float Closest { get; private set; }
    public readonly BoundingFrustum View = new(Matrix.Identity);
    /// <summary>Of the view along the sunbeams: where away from it, and how far out.</summary>
    public readonly List<Vector4> Sides = new();
    /// <summary>So many copies were behind walls.</summary>
    public int LeftOut { get; private set; }
    Sights _now;
    int[] _found = [];                       // the copies in view, batch by batch, and their level of detail
    byte[] _band = [];
    readonly PlainOcclusion _hidden = new();
    readonly Vector3[] _ends = new Vector3[8];

    /// <summary>For so many copies in all batches together. False: there was enough.</summary>
    public bool MakeRoom(int copies)
    {
        if (Places.Length > 0 && _found.Length >= copies) return false;
        Places = new Copy[copies * (1 + CelRenderer.CascadeCount)];
        (_found, _band) = (new int[copies], new byte[copies]);
        return true;
    }

    /// <summary>
    /// Picks the copies to draw. What would be smaller than a few pixels is left out, and of far copies the features smaller than one.
    /// </summary>
    public void Find(Batch[] batches, in Sights now, HillMap? hills, SmallPicture? small)
    {
        _now = now;
        var (viewProjection, eye, pixelsPerMeter) = (now.ViewProjection, now.Eye, now.PixelsPerMeter);
        const float smallest = 2.5f;                                    // pixels from the middle of a copy to its edge
        View.Matrix = viewProjection;
        int at = 0;
        _looked = false;
        Closest = CelRenderer.DepthStart;                                          // more makes no difference
        float wide = CelRenderer.Corner(viewProjection);
        int all = 0;                                                    // copies found
        // Trees after everything else: most of those on hills stand behind buildings, and are passed over group by group
        for (int turn = 0; turn < 2; turn++)
        {
            if (turn == 1) AddWalls(batches, viewProjection, eye, pixelsPerMeter);
            foreach (var b in batches)
            {
                bool late = b.Trees && b.Groups.Length > 0;
                if (late != (turn == 1)) continue;
                if (b.Full > 0) { FindFar(b, eye, small != null); continue; }
                float most = small != null && (b.Tinted is Tinted.City or Tinted.Lamp) ? small.Reach : float.MaxValue, last = Last(b.Radius);
                float Last(float radius) => Math.Min(Math.Min(radius * pixelsPerMeter / smallest, b.Until - radius), most);
                var shift = new Vector3(b.From.X - _now.Origin.X, b.From.Y - _now.Origin.Y, 0);     // from the batch's point to the renderer's
                // ---- the view: which copies, and in which band
                b.Found = (all, all);
                if (small?.Without == b || b.AtNight && !_now.Night) continue;
                for (int g = 0, next = 0; g < Math.Max(b.Groups.Length, 1); g++)
                {
                    int from = 0, to = b.Count;
                    bool whole = false;
                    if (b.Groups.Length > 0)
                    {
                        if (next < b.Blocks.Length && b.Blocks[next] is var block && g == block.Start)
                        {
                            next++;
                            if (Vector3.Distance(block.Center + shift, eye) - block.Radius > last || View.Contains(new BoundingSphere(block.Center + shift, block.Radius)) == ContainmentType.Disjoint) { g += block.Count - 1; continue; }
                        }
                        ref readonly var group = ref b.Groups[g];
                        var center = group.Center + shift;
                        if (Vector3.Distance(center, eye) - group.Radius > last) continue;
                        var seen = View.Contains(new BoundingSphere(center, group.Radius));
                        if (seen == ContainmentType.Disjoint) continue;
                        whole = seen == ContainmentType.Contains;
                        if (late && !_hidden.Open && _hidden.Hides(center, group.Half)) continue;
                        (from, to) = (group.Start, group.Start + group.Count);
                    }
                    for (int i = from; i < to; i++)
                    {
                        var center = b.Centers[i] + shift;
                        float radius = b.RadiusOf(i), d = Math.Max(Vector3.Distance(center, eye) - radius, 0);
                        if (d > Last(radius) || !whole && View.Contains(new BoundingSphere(center, radius)) == ContainmentType.Disjoint) continue;
                        if (d < Closest * wide) Closest = OldCulling.Closest(b.Model, b.Places[i].By(shift), eye, viewProjection, Closest);
                        int k = 0;
                        float counts = b.Trees ? Math.Min(d * Batch.Counts(b.Places[i]), Batch.Farthermost) : d;
                        if (b.Small && counts > CelRenderer.LineBands[CelRenderer.FarBand] * (1 + Batch.Soft)) continue;
                        while (counts >= CelRenderer.LineBands[k]) k++;
                        for (int c = 0; c < 3 && b.Trees && b.Far != null; c++)
                            if (Math.Abs(counts / CelRenderer.LineBands[CelRenderer.FarBand - 1 + c] - 1) < Batch.Soft && (c == 0 || c == 1 && (b.Farthest != null || b.Small) || c == 2 && b.Distant != null)) k = CelRenderer.LineBands.Length + c;
                        if (small == null && Batch.Boxed(Vector3.Distance(center, eye), b.End(pixelsPerMeter, radius)) > 0) k = CelRenderer.LineBands.Length + 1;
                        (_found[all], _band[all++]) = (i, (byte)k);
                    }
                }
                b.Found.End = all;
            }
        }
        LeaveOutHidden(batches, eye);
        LeftOut = all - batches.Sum(b => b.Found.End - b.Found.Start);
        View.GetCorners(_ends);
        _ends[3] = eye;                                                 // and the far corners come after it
        CelRenderer.Outline(_ends.AsSpan(3), _now.Light, Sides);
        TakeAll(batches, eye, pixelsPerMeter, smallest, hills, at);
        // shop fronts: the same copies, one kind after the other in each level and map
        foreach (var b in batches)
        {
            if (b.Sources.Length == 1) continue;
            foreach (var (starts, counts, of) in new (int[], int[], Func<Batch, (int[], int[])>)[] { (b.ViewStart, b.ViewCount, s => (s.ViewStart, s.ViewCount)), (b.ShadowStart, b.ShadowCount, s => (s.ShadowStart, s.ShadowCount)) })
                for (int k = 0; k < starts.Length; k++)
                {
                    starts[k] = Count;
                    foreach (var s in b.Sources)
                    {
                        var (from, count) = of(s);
                        for (int i = 0; i < count[k]; i++) Places[Count++] = s.Shared(Places[from[k] + i]);
                        LeftOver += count[k];
                        count[k] = 0;
                    }
                    counts[k] = Count - starts[k];
                }
        }
        // what looks the same from afar: the copies of all of them after each other, for the first one's far model, see FarKin
        foreach (var b in batches)
        {
            if (b.Afar == null || b.Afar.Length == 0) continue;
            for (int k = b.FarFrom; k < b.ViewStart.Length; k++)
            {
                var had = Array.ConvertAll(b.Afar, s => (From: s.ViewStart[k], Count: s.ViewCount[k]));
                b.ViewStart[k] = Count;
                for (int n = 0; n < had.Length; n++)
                {
                    for (int i = 0; i < had[n].Count; i++) Places[Count++] = Places[had[n].From + i];
                    LeftOver += had[n].Count;
                    b.Afar[n].ViewCount[k] = 0;
                }
                b.ViewCount[k] = Count - b.ViewStart[k];
            }
        }
        // what throws the same shadows: the copies of all of them after each other, for the first one's model, see CasterKin
        foreach (var b in batches)
        {
            if (b.Casters == b.Sources || b.Casters.Length == 0) continue;
            for (int c = 0; c < b.ShadowStart.Length; c++)
            {
                var had = Array.ConvertAll(b.Casters, s => (From: s.ShadowStart[c], Count: s.ShadowCount[c]));
                b.ShadowStart[c] = Count;
                for (int n = 0; n < had.Length; n++)
                {
                    for (int i = 0; i < had[n].Count; i++) Places[Count++] = Places[had[n].From + i];
                    LeftOver += had[n].Count;
                    b.Casters[n].ShadowCount[c] = 0;
                }
                b.ShadowCount[c] = Count - b.ShadowStart[c];
            }
        }
    }

    /// <summary>Copies that are in the list a second time, for the model that shop fronts share, or for the one that throws the shadows of its kin.</summary>
    public int LeftOver { get; private set; }

    void TakeAll(Batch[] batches, Vector3 eye, float pixelsPerMeter, float smallest, HillMap? hills, int at)
    {
        LeftOver = 0;
        // ---- what is drawn: the copies of the view band by band, then those of each cascade
        Span<int> count = stackalloc int[CelRenderer.LineBands.Length + 3];
        foreach (var b in batches)
        {
            if (b.Full > 0) continue;
            var shift = new Vector3(b.From.X - _now.Origin.X, b.From.Y - _now.Origin.Y, 0);
            int groups = Math.Max(b.Groups.Length, 1), found = b.Found.End - b.Found.Start;
            count.Clear();
            for (int n = b.Found.Start; n < b.Found.End; n++) count[_band[n]]++;
            float near = 0;
            for (int k = 0; k < CelRenderer.LineBands.Length; k++)
            {
                b.ViewStart[k] = at;
                b.ViewCount[k] = count[k];
                at += count[k];
                b.LodEdges[k] = b.Trees && k >= CelRenderer.FarBand ? 0 : b.At(k).EdgesFrom(5 * near / pixelsPerMeter);      // the shader has fully faded features under 5 pixels
                b.LodTriangles[k] = k > CelRenderer.FarBand && b.At(k) == b.At(CelRenderer.FarBand) ? b.LodTriangles[CelRenderer.FarBand] : b.At(k).TrianglesFrom(Math.Min(near, CelRenderer.LineBands[CelRenderer.FarBand]) / pixelsPerMeter);
                b.LodReflections[k] = k > CelRenderer.FarBand ? b.LodReflections[CelRenderer.FarBand] : b.At(k).ReflectionsFrom(near / pixelsPerMeter);
                near = CelRenderer.LineBands[k];
                count[k] = b.ViewStart[k];
            }
            for (int k = CelRenderer.LineBands.Length; k < count.Length; k++)
            {
                (b.ViewStart[k], b.ViewCount[k]) = (at, count[k]);
                at += count[k];
                count[k] = b.ViewStart[k];
            }
            for (int n = b.Found.Start; n < b.Found.End; n++)
            {
                ref var place = ref Places[count[_band[n]]++];
                place = b.Places[_found[n]].By(shift);
                if (_band[n] >= CelRenderer.LineBands.Length && !b.Trees) place.Lean = Batch.Boxed(Vector3.Distance(b.Centers[_found[n]] + shift, eye), b.End(pixelsPerMeter, b.RadiusOf(_found[n])));
                else if (_band[n] >= CelRenderer.LineBands.Length) place.Lean = (Math.Max(Vector3.Distance(b.Centers[_found[n]] + shift, eye) - b.Radius, 0) * Batch.Counts(place) / CelRenderer.LineBands[CelRenderer.FarBand - 1 + _band[n] - CelRenderer.LineBands.Length] - 1) / Batch.Soft / 2 + .5f;
            }

            if (b.Model.Sections.Length > 0 && found > 0) b.FindRuns(View, eye, shift, pixelsPerMeter, smallest);
            if (!b.CastsShadow) continue;
            if (b.AtNight && !_now.Night) { Array.Clear(b.ShadowCount); continue; }
            for (int c = 0; c < Math.Min(_now.Maps, b.ShadowMaps); c++)
            {
                b.ShadowStart[c] = at;
                float down = b.Caster(c).Down;
                for (int g = 0, next = 0; g < groups; g++)
                {
                    int from = 0, to = b.Count;
                    if (b.Groups.Length > 0)
                    {
                        if (next < b.Blocks.Length && b.Blocks[next] is var block && g == block.Start)
                        {
                            next++;
                            if (!CelRenderer.Casts(Vector3.Transform(block.Center + shift, _now.Light), block.Radius, _now.Cascades, c, Sides)) { g += block.Count - 1; continue; }
                        }
                        ref readonly var group = ref b.Groups[g];
                        if (!CelRenderer.Casts(Vector3.Transform(group.Center + shift, _now.Light), group.Radius, _now.Cascades, c, Sides) || !CelRenderer.AllShadows && hills != null && b.Shaded(g, hills)) continue;
                        (from, to) = (group.Start, group.Start + group.Count);
                    }
                    for (int i = from; i < to; i++)
                        if (CelRenderer.Casts(Vector3.Transform(b.Centers[i] + shift, _now.Light), b.RadiusOf(i), _now.Cascades, c, Sides))
                        {
                            Places[at] = b.Places[i].By(shift);
                            if (b.Trees) Places[at].Lean = down;
                            at++;
                        }
                }
                b.ShadowCount[c] = at - b.ShadowStart[c];
                if (b.Model.Sections.Length == 0 || b.ShadowCount[c] == 0) continue;
                b.FindShadowRuns(c, shift, _now.Light, _now.Cascades, Sides, 0);
            }
        }
        Count = at;
    }

    bool _looked;                            // at a square, in this picture, see LandWoods.Sight
    /// <summary>How many of the trees of a square far away are in the picture. One group, so two draws at most.</summary>
    void FindFar(Batch b, Vector3 eye, bool small)
    {
        (b.Shown, b.Round, b.Found) = (0, 0, default);
        if (small) return;
        b.Left = b.Going ? Math.Max(b.Left - .011f, 0) : 1;
        ref readonly var group = ref b.Groups[0];
        var center = group.Center + new Vector3(b.From.X - _now.Origin.X, b.From.Y - _now.Origin.Y, 0);
        int shown = (int)(group.Count * Math.Min(LandWoods.Share(Vector3.Distance(center, eye)) / b.Full, 1) * b.Left);
        if (shown == 0 || View.Contains(new BoundingSphere(center, group.Radius)) == ContainmentType.Disjoint || !_hidden.Open && _hidden.Hides(center, group.Half)) return;
        if (b.Sight is { } sight)
        {
            var at = eye + new Vector3(_now.Origin.X, _now.Origin.Y, 0);
            if (sight.Old(at) && !_looked)
            {
                sight.Look(at);
                _looked = true;
            }
            if (!sight.Seen) return;
        }
        (b.Shown, b.Round) = (shown, (int)(shown * LandWoods.Round(Vector3.Distance(center, eye))));
    }

    /// <summary>Draws the walls of what was found in the view, except of trees, which have none.</summary>
    void AddWalls(Batch[] batches, in Matrix viewProjection, Vector3 eye, float pixelsPerMeter)
    {
        const float large = 50;                                         // pixels from the middle of a copy to its edge: smaller ones hide little
        _hidden.Begin(viewProjection, eye, _now.Aspect);
        foreach (var b in batches)
        {
            if (b.Trees || b.Found.Start == b.Found.End || b.Model.Walls.Length == 0 && (b.Far == null || b.Far.Walls.Length == 0)) continue;
            var shift = new Vector3(b.From.X - _now.Origin.X, b.From.Y - _now.Origin.Y, 0);
            for (int n = b.Found.Start; n < b.Found.End; n++)
                if (Vector3.Distance(b.Centers[_found[n]] + shift, eye) * large < b.RadiusOf(_found[n]) * pixelsPerMeter) _hidden.Add(b.At(Math.Min(_band[n], CelRenderer.LineBands.Length - 1)).Of(b.Places[_found[n]]).Walls, b.Places[_found[n]].By(shift));
        }
    }

    /// <summary>Takes the copies that stand behind walls out of what was found in the view. They still throw their shadows.</summary>
    void LeaveOutHidden(Batch[] batches, Vector3 eye)
    {
        const int Many = 8;
        if (_hidden.Open) return;
        foreach (var b in batches)
        {
            var shift = new Vector3(b.From.X - _now.Origin.X, b.From.Y - _now.Origin.Y, 0);
            int kept = b.Found.Start, g = 0;
            for (int n = b.Found.Start; n < b.Found.End; n++)
            {
                // woods: thousands of copies, most of them behind something together
                if (b.Groups.Length > 0 && _found[n] >= b.Groups[g].Start)
                {
                    while (_found[n] >= b.Groups[g].Start + b.Groups[g].Count) g++;
                    ref readonly var group = ref b.Groups[g];
                    int end = group.Start + group.Count, last = n;
                    while (last < b.Found.End && _found[last] < end) last++;
                    if (last - n > Many && !b.Trees && _hidden.Hides(new(-group.Half, group.Half), new Copy(new Vector4(group.Center + shift, 0)))) { n = last - 1; continue; }
                    // far away each is so few triangles that testing it takes longer than drawing it
                    if (last - n > Many && Vector3.Distance(group.Center + shift, eye) - group.Radius > CelRenderer.LineBands[CelRenderer.FarBand])
                    {
                        for (; n < last; n++) (_found[kept], _band[kept++]) = (_found[n], _band[n]);
                        n--;
                        continue;
                    }
                    if (++g == b.Groups.Length) g--;
                }
                ref readonly var place = ref b.Places[_found[n]];
                bool hides;
                if (b.Trees)
                {
                    var (middle, half) = b.Around(place);
                    hides = _hidden.Hides(new Vector3(place.Place.X, place.Place.Y, place.Place.Z) + shift + middle, half);
                }
                else hides = _hidden.Hides(b.Model.Lower.Length > 0 ? b.Model.Of(place).Box : b.Box, place.By(shift));
                if (!hides) (_found[kept], _band[kept++]) = (_found[n], _band[n]);
            }
            b.Found.End = kept;
        }
    }
}

/// <summary>Occlusion as it was.</summary>
sealed class PlainOcclusion
{
    const int Wide = 240;                                        // cells across the view
    const float Start = .1f;                                     // meters ahead: walls are cut off there
    const MethodImplOptions Fast = MethodImplOptions.AggressiveOptimization;       // at full speed from the first frame
    int _high;
    float[] _near = Array.Empty<float>();                        // of each cell: 1 / meters ahead of the closest wall that covers it, or 0
    Matrix _view;
    Vector3 _eye;
    int _covered;
    float _cells;                                                // that a square meter covers, a meter ahead
    Vector4[] _corners = new Vector4[16], _cut = new Vector4[16];   // on the screen: cells, and 1 / meters ahead in Z
    bool[] _inner = new bool[16], _cutInner = new bool[16];

    public void Begin(in Matrix viewProjection, Vector3 eye, float aspect)
    {
        (_view, _eye, _covered) = (viewProjection, eye, 0);
        int high = Math.Max((int)MathF.Round(Wide / aspect), 1);
        if (high != _high) _near = new float[Wide * (_high = high)];
        else Array.Clear(_near);
        float up = new Vector3(viewProjection.M12, viewProjection.M22, viewProjection.M32).Length() * _high / 2;
        _cells = up * up;
    }

    /// <summary>Draws the walls of a copy that face the eye.</summary>
    [MethodImpl(Fast)]
    public void Add(CelModel.Wall[] walls, in Copy copy)
    {
        const float least = 36;                                  // cells
        var turn = copy.Turn;
        var place = new Vector3(copy.Place.X, copy.Place.Y, copy.Place.Z);
        var from = Vector3.TransformNormal(_eye - place, Matrix.Transpose(turn));             // the eye, as the model sees it
        turn.Translation = place;
        var all = turn * _view;
        foreach (var w in walls)
        {
            var way = from - w.Corners[0];
            float ahead = Vector3.Dot(w.Normal, way), far = way.LengthSquared();
            if (ahead <= .01f || w.Area * ahead * _cells < least * far * MathF.Sqrt(far)) continue;      // faces away, or covers few cells
            int n = w.Corners.Length;
            for (int i = 0; i < n; i++)
            {
                _corners[i] = Vector4.Transform(w.Corners[i], all);
                // where another wall in view goes on, there is no gap
                _inner[i] = w.Beside[i] >= 0 && Faces(walls[w.Beside[i]], from);
            }
            n = Cut(n);
            if (n >= 3) Fill(n);
        }
        static bool Faces(in CelModel.Wall w, Vector3 from) => Vector3.Dot(w.Normal, from - w.Corners[0]) > .01f;
    }

    /// <summary>Leaves out what is behind the eye, and puts the rest on the screen.</summary>
    [MethodImpl(Fast)]
    int Cut(int n)
    {
        int m = 0;
        for (int i = 0; i < n; i++)
        {
            Vector4 a = _corners[i], b = _corners[(i + 1) % n];
            bool ahead = a.W > Start, next = b.W > Start;
            if (ahead) (_cut[m], _cutInner[m++]) = (a, _inner[i]);
            if (ahead != next)
            {
                var at = Vector4.Lerp(a, b, (Start - a.W) / (b.W - a.W));
                (_cut[m], _cutInner[m++]) = (at, !ahead && _inner[i]);
            }
        }
        (_corners, _cut, _inner, _cutInner) = (_cut, _corners, _cutInner, _inner);
        for (int i = 0; i < m; i++)
        {
            var c = _corners[i];
            _corners[i] = new((c.X / c.W + 1) * Wide / 2, (1 - c.Y / c.W) * _high / 2, 1 / c.W, 0);
        }
        return m;
    }

    [MethodImpl(Fast)]
    void Fill(int n)
    {
        float top = float.MaxValue, bottom = float.MinValue, area = 0;
        for (int i = 0; i < n; i++)
        {
            Vector4 a = _corners[i], b = _corners[(i + 1) % n];
            (top, bottom) = (Math.Min(top, a.Y), Math.Max(bottom, a.Y));
            area += a.X * b.Y - a.Y * b.X;
        }
        if (MathF.Abs(area) < 8) return;
        // 1 / distance is a plane on the screen: taken from the three corners that span the most
        Vector4 p = _corners[0], q = default, r = default;
        float most = 0;
        for (int i = 1; i + 1 < n; i++)
        {
            float a = (_corners[i].X - p.X) * (_corners[i + 1].Y - p.Y) - (_corners[i].Y - p.Y) * (_corners[i + 1].X - p.X);
            if (MathF.Abs(a) > MathF.Abs(most)) (most, q, r) = (a, _corners[i], _corners[i + 1]);
        }
        if (MathF.Abs(most) < 1) return;
        float dx = ((q.Z - p.Z) * (r.Y - p.Y) - (r.Z - p.Z) * (q.Y - p.Y)) / most, dy = ((r.Z - p.Z) * (q.X - p.X) - (q.Z - p.Z) * (r.X - p.X)) / most;
        float least = p.Z - p.X * dx - p.Y * dy - (MathF.Abs(dx) + MathF.Abs(dy)) / 2;       // at the farthest corner of a cell
        float sign = MathF.Sign(area);
        for (int y = Math.Max((int)top, 0); y < Math.Min((int)bottom + 1, _high); y++)
        {
            float middle = y + .5f, left = 0, right = Wide;
            for (int i = 0; i < n && left < right; i++)
            {
                Vector4 a = _corners[i], b = _corners[(i + 1) % n];
                float ex = -(b.Y - a.Y) * sign, ey = (b.X - a.X) * sign;                       // inside: ex * x + ey * y + rest >= 0
                float inside = ex * -a.X + ey * (middle - a.Y) - (_inner[i] ? 0 : (MathF.Abs(ex) + MathF.Abs(ey)) / 2);
                if (ex > 1e-6f) left = Math.Max(left, -inside / ex);
                else if (ex < -1e-6f) right = Math.Min(right, -inside / ex);
                else if (inside < 0) right = -1;
            }
            int x = (int)MathF.Ceiling(left - .5f), end = Math.Min((int)MathF.Floor(right - .5f) + 1, Wide);          // cells whose middle lies between
            if (x >= end) continue;
            _covered += end - x;
            var row = _near.AsSpan(y * Wide, Wide);
            float first = least + middle * dy;
            var steps = new Vector<float>(Indices) * dx;
            for (; x + Vector<float>.Count <= end; x += Vector<float>.Count)
                System.Numerics.Vector.Max(new Vector<float>(row[x..]), new Vector<float>(first + (x + .5f) * dx) + steps).CopyTo(row[x..]);
            for (; x < end; x++) row[x] = Math.Max(row[x], first + (x + .5f) * dx);
        }
    }
    static readonly float[] Indices = Enumerable.Range(0, Vector<float>.Count).Select(i => (float)i).ToArray();

    /// <summary>Too little is covered to look for anything behind it.</summary>
    public bool Open => _covered < _near.Length / 6;

    /// <summary>Is all of a copy's box behind walls? A little nearer and larger than it is, because outlines are drawn around it and in front of it.</summary>
    [MethodImpl(Fast)]
    public bool Hides(in BoundingBox box, in Copy copy)
    {
        var turn = copy.Turn;
        turn.Translation = new(copy.Place.X, copy.Place.Y, copy.Place.Z);
        return Hides((box.Min + box.Max) / 2, (box.Max - box.Min) / 2, turn * _view);
    }

    /// <summary>The same for a box that isn't turned, which is much faster.</summary>
    [MethodImpl(Fast)]
    public bool Hides(Vector3 middle, Vector3 half) => Hides(middle, half, _view);

    [MethodImpl(Fast)]
    bool Hides(Vector3 middle, Vector3 half, in Matrix all)
    {
        var c = Vector4.Transform(middle, all);
        // most of what is in view is found out by the cell in its middle
        if (c.W < Start) return false;
        int column = (int)((c.X / c.W + 1) * Wide / 2), line = (int)((1 - c.Y / c.W) * _high / 2);
        if (column >= 0 && column < Wide && line >= 0 && line < _high && _near[line * Wide + column] * c.W < 1) return false;
        Vector4 x = new Vector4(all.M11, all.M12, all.M13, all.M14) * half.X, y = new Vector4(all.M21, all.M22, all.M23, all.M24) * half.Y, z = new Vector4(all.M31, all.M32, all.M33, all.M34) * half.Z;
        float closest = c.W - MathF.Abs(x.W) - MathF.Abs(y.W) - MathF.Abs(z.W);
        closest -= .15f + closest * .01f;
        if (closest < Start) return false;
        float left = float.MaxValue, right = float.MinValue, low = float.MaxValue, high = float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            var p = c + ((i & 1) == 0 ? x : -x) + ((i & 2) == 0 ? y : -y) + ((i & 4) == 0 ? z : -z);
            float u = p.X / p.W, v = p.Y / p.W;
            (left, right, low, high) = (Math.Min(left, u), Math.Max(right, u), Math.Min(low, v), Math.Max(high, v));
        }
        int x0 = Math.Max((int)MathF.Floor((left + 1) * Wide / 2) - 1, 0), x1 = Math.Min((int)MathF.Floor((right + 1) * Wide / 2) + 2, Wide);
        int y0 = Math.Max((int)MathF.Floor((1 - high) * _high / 2) - 1, 0), y1 = Math.Min((int)MathF.Floor((1 - low) * _high / 2) + 2, _high);
        float near = 1 / closest;
        var nears = new Vector<float>(near);
        for (int r = y0; r < y1; r++)
        {
            var row = _near.AsSpan(r * Wide, Wide);
            int i = x0;
            for (; i + Vector<float>.Count <= x1; i += Vector<float>.Count) if (System.Numerics.Vector.LessThanAny(new Vector<float>(row[i..]), nears)) return false;
            for (; i < x1; i++) if (row[i] < near) return false;
        }
        return true;
    }
}
