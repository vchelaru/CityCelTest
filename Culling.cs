using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
#if PLAIN_FOUR
using CityCelTest.Plain;
using Four = CityCelTest.Plain.Four;
#else
using System.Runtime.Intrinsics;
using Four = System.Runtime.Intrinsics.Vector128<float>;
#endif

namespace CityCelTest;

/// <summary>What culling has to know about a picture. Light: the world as the sun sees it. Cascades: see CelRenderer.FitCascades. Maps: how many of them are in use. Old: those that are not drawn now, see FarMaps; null: every map is drawn in every frame. Bends: see Sway.Most. Origin: the point of the world that all of it counts from.</summary>
readonly record struct Sights(Matrix ViewProjection, Vector3 Eye, float PixelsPerMeter, float Aspect, System.Numerics.Vector2 Origin, Matrix Light, Vector3 Sun, Vector4[] Cascades, int Maps, bool Night, bool[]? Old = null, float Bends = 0, float Farther = 1)
{
    /// <summary>How far the wind can move the highest tree of a batch, in meters: about twice as high as its ball reaches.</summary>
    public float Room(Batch b) => b.Sways ? Bends * b.Radius * 2.2f : 0;
}

/// <summary>Picks what is drawn: in the picture, and in each of the shadow maps. It needs no graphics card.</summary>
sealed class Culling
{
    /// <summary>The copies to draw, so many of them. Which belong to a batch: ViewStart, ViewCount, ShadowStart and ShadowCount there.</summary>
    public Copy[] Places { get; private set; } = [];
    public int Count { get; private set; }
    /// <summary>The closest surface in the picture, in meters ahead.</summary>
    public float Closest { get; private set; }
    public readonly BoundingFrustum View = new(Matrix.Identity);
    /// <summary>What limits the things whose shadow can be in view, see CelRenderer.Outline.</summary>
    public readonly List<Vector4> Sides = new();
    readonly List<Vector4> _wideSides = new();                      // the same for the maps that take turns
    public List<Vector4> SidesOf(int c) => Late(c) ? _wideSides : Sides;
    bool Late(int c) => _now.Old != null && FarMaps.Has(c);
    const MethodImplOptions Fast = MethodImplOptions.AggressiveOptimization;       // at full speed from the first frame
    /// <summary>Pixels from the middle of a copy to its edge. Smaller ones are left out.</summary>
    public const float Smallest = 2.5f;
    Sights _now;
    int[] _found = [];                       // the copies in view, batch by batch, and their level of detail
    byte[] _band = [];
    readonly Occlusion _hidden = new();
    readonly Vector3[] _ends = new Vector3[8], _wide = new Vector3[5];

    /// <summary>The eye and the four far corners of a view.</summary>
    public ReadOnlySpan<Vector3> Ends(in Matrix viewProjection, Vector3 eye)
    {
        View.Matrix = viewProjection;
        View.GetCorners(_ends);
        _ends[3] = eye;                                                 // and the far corners come after it
        return _ends.AsSpan(3);
    }

    /// <summary>For so many copies in all batches together. False: there was enough.</summary>
    public bool MakeRoom(int copies)
    {
        if (Places.Length > 0 && _found.Length >= copies) return false;
        Places = new Copy[copies * (1 + CelRenderer.CascadeCount)];
        _roomFor = null;
        (_found, _band) = (new int[copies], new byte[copies]);
        return true;
    }

    /// <summary>
    /// Picks the copies to draw. What would be smaller than a few pixels is left out, and of far copies the features smaller than one.
    /// </summary>
    [MethodImpl(Fast)]
    public void Find(Batch[] batches, in Sights now, HillMap? hills, SmallPicture? small)
    {
        _now = now;
        if (!ReferenceEquals(batches, _roomFor))
        {
            // the lists of outlines that batches share, see LineKin
            _roomFor = batches;
            int room = _found.Length * (1 + CelRenderer.CascadeCount) + LineKin.Room(batches);
            if (Places.Length < room) Places = new Copy[room];
        }
        var (viewProjection, eye, pixelsPerMeter) = (now.ViewProjection, now.Eye, now.PixelsPerMeter);
        View.Matrix = viewProjection;
        var view = new Planes(View);
        int at = 0;
        Lines = 0;
        _looked = false;
        Closest = CelRenderer.DepthStart;                                          // more makes no difference
        float wide = CelRenderer.Corner(viewProjection);
        FindAround(batches, eye, small, wide);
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
                float most = small != null && (b.Tinted is Tinted.City or Tinted.Lamp) ? small.Reach : float.MaxValue, last = Last(b.Radius), room = now.Room(b);
                var shift = new Vector3(b.From.X - _now.Origin.X, b.From.Y - _now.Origin.Y, 0);     // from the batch's point to the renderer's
                float Last(float radius) => Math.Min(Math.Min(radius * pixelsPerMeter / Smallest, b.Until - radius), most);
                // ---- the view: which copies, and in which band
                b.Found = (all, all);
                Array.Fill(b.Near, float.MaxValue);
                if (small?.Without == b || b.AtNight && !_now.Night) continue;
                bool vehicle = _around.Count > 0 && !b.Own && (b.Model.Car || b.Tinted == Tinted.Lamp);
                for (int g = 0, next = 0; g < Math.Max(b.Groups.Length, 1); g++)
                {
                    int from = 0, to = b.Count;
                    bool whole = false;
                    if (b.Groups.Length > 0)
                    {
                        if (next < b.Blocks.Length && b.Blocks[next] is var block && g == block.Start)
                        {
                            next++;
                            if (Vector3.Distance(block.Center + shift, eye) - block.Radius > last || view.Misses(block.Center + shift, block.Radius + room)) { g += block.Count - 1; continue; }
                        }
                        ref readonly var group = ref b.Groups[g];
                        var center = group.Center + shift;
                        float away = Vector3.Distance(center, eye);
                        if (away - group.Radius > last) continue;
                        if (view.Misses(center, group.Radius + room)) continue;
                        whole = view.Holds(center, group.Radius);
                        if (late && !_hidden.Open && _hidden.Hides(center, group.Half + new Vector3(room))) continue;
                        (from, to) = (group.Start, group.Start + group.Count);
                        // trees of which each is on its last level, all in view and none too small: thousands in a town's view, and none is looked at by itself
                        if (late && whole && (away - group.Radius) * Batch.CountsLeast >= CelRenderer.LineBands[^2] * (1 + Batch.Soft) && away + group.Radius <= last && b.Until == float.MaxValue && Batch.Farthermost == float.MaxValue && b.RadiusOf(from) == b.Radius)
                        {
                            if (b.Small) continue;
                            byte level = (byte)(CelRenderer.LineBands.Length - 1);
                            for (int i = from; i < to; i++) (_found[all], _band[all++]) = (i, level);
                            b.Near[level] = Math.Min(b.Near[level], away - group.Radius + b.Radius);
                            continue;
                        }
                    }
                    for (int i = from; i < to; i++)
                    {
                        var center = b.Centers[i] + shift;
                        float radius = b.RadiusOf(i), middle = Vector3.Distance(center, eye), d = Math.Max(middle - radius, 0);
                        if (d > (radius == b.Radius ? last : Last(radius)) || !whole && view.Misses(center, radius + room)) continue;
                        if (vehicle && IsAround(center)) continue;
                        if (d - room < Closest * wide) Closest = Math.Min(Closest, b.Model.Closest(b.Places[i].By(shift), eye, viewProjection, Closest + room) - room);
                        int k = 0;
                        float counts = b.Trees ? Math.Min(d * Batch.Counts(b.Places[i]), Batch.Farthermost) : d / _now.Farther;        // by the pixels it is drawn with, see CelRenderer.Farther
                        if (b.Small && counts > CelRenderer.LineBands[CelRenderer.FarBand] * (1 + Batch.Soft)) continue;
                        while (counts >= CelRenderer.LineBands[k]) k++;
                        for (int c = 0; c < 3 && b.Trees && b.Far != null; c++)
                            if (Math.Abs(counts / CelRenderer.LineBands[CelRenderer.FarBand - 1 + c] - 1) < Batch.Soft && (c == 0 || c == 1 && (b.Farthest != null || b.Small) || c == 2 && b.Distant != null)) k = CelRenderer.LineBands.Length + c;
                        if (small == null && Batch.Boxed(middle, b.End(pixelsPerMeter, radius)) > 0) k = CelRenderer.LineBands.Length + 1;
                        (_found[all], _band[all++]) = (i, (byte)k);
                        if (middle < b.Near[k]) b.Near[k] = middle;
                    }
                }
                b.Found.End = all;
            }
        }
        LeaveOutHidden(batches, eye);
        var ends = Ends(viewProjection, eye);
        CelRenderer.Outline(ends, _now.Light, Sides);
        if (_now.Old != null)
        {
            FarMaps.Widen(ends, _wide);
            CelRenderer.Outline(_wide, _now.Light, _wideSides);
        }

        // ---- what is drawn: the copies of the view band by band, then those of each cascade
        FindBeams();
        foreach (var b in batches)
        {
            if (b.Full > 0 || b.Joined) continue;                       // it draws nothing itself
            var shift = new Vector3(b.From.X - _now.Origin.X, b.From.Y - _now.Origin.Y, 0);
            if (!Array.Exists(b.Sources, Found) && (b.Afar == null || !Array.Exists(b.Afar, Found))) Array.Clear(b.ViewCount);
            else
            {
                at = TakeView(b, at);
                if (b.Model.Sections.Length > 0) b.FindRuns(View, eye, shift, pixelsPerMeter, Smallest);
            }
            if (b.Outlined is { Length: > 0 }) at = TakeLines(b, at);
            if (!b.CastsShadow) continue;
            if (b.AtNight && !_now.Night) { Array.Clear(b.ShadowCount); continue; }
            for (int c = 0; c < Math.Min(_now.Maps, b.ShadowMaps); c++)
            {
                b.ShadowStart[c] = at;
                foreach (var s in b.Casters) at = TakeShadow(s, c, new(s.From.X - _now.Origin.X, s.From.Y - _now.Origin.Y, 0), hills, at);
                b.ShadowCount[c] = at - b.ShadowStart[c];
                if (b.Model.Sections.Length > 0 && b.ShadowCount[c] > 0) b.FindShadowRuns(c, shift, _now.Light, _now.Cascades, SidesOf(c), Late(c) ? FarMaps.Moves : 0);
            }
        }
        Count = at;
    }
    static readonly Predicate<Batch> Found = b => b.Found.Start < b.Found.End;

    /// <summary>
    /// For a mark: which batches have a copy at this place, counted from the origin, in the lists of the last picture, and in which level of detail, as "model:level",
    /// or "lines of model:level" for a list of outlines. None: it is not drawn, whatever a ray hits there.
    /// </summary>
    internal List<string> Draws(Batch[] batches, Vector3 at)
    {
        var found = new List<string>();
        bool Here(int start, int count)
        {
            for (int i = start; i < start + count; i++) if (Vector3.DistanceSquared(new(Places[i].Place.X, Places[i].Place.Y, Places[i].Place.Z), at) < .01f) return true;
            return false;
        }
        foreach (var b in batches)
        {
            if (b.Full > 0 || b.Joined) continue;
            for (int k = 0; k < b.ViewCount.Length; k++) if (Here(b.ViewStart[k], b.ViewCount[k])) found.Add($"{b.Model.Name}:{k}");
            for (int k = 0; b.Outlined is { Length: > 0 } && k < b.LineCount.Length; k++) if (Here(b.LineStart[k], b.LineCount[k])) found.Add($"lines of {b.Model.Name}:{k}");
        }
        return found;
    }

    /// <summary>A vehicle that the eye is in, as a truck right behind the car. It isn't drawn in that view, but keeps its shadow. Back: into its own coordinates.</summary>
    readonly record struct Vehicle(Batch Batch, int Copy, Vector3 At, Matrix Back, BoundingBox Box)
    {
        public bool Holds(Vector3 p, float room)
        {
            p = Vector3.TransformNormal(p - At, Back);
            return p.X > Box.Min.X - room && p.X < Box.Max.X + room && p.Y > Box.Min.Y - room && p.Y < Box.Max.Y + room && p.Z > Box.Min.Z - room && p.Z < Box.Max.Z + room;
        }
    }
    /// <summary>In this picture, and what it was in the last main and in the last small one.</summary>
    List<Vehicle> _around = new(), _aroundMain = new(), _aroundSmall = new(), _spare = new();

    /// <summary>Finds the vehicles that the eye is in, or so close to that the near plane would cut them open. One that is left out comes back only a little farther away, so that it doesn't flicker while it creeps there.
    /// In the mirror one that touches the car is as close as that and has to stay, so there only the eye itself counts.</summary>
    void FindAround(Batch[] batches, Vector3 eye, SmallPicture? small, float wide)
    {
        const float more = .2f;
        float near = small == null ? CelRenderer.Near * wide : 0;
        var last = small == null ? _aroundMain : _aroundSmall;
        (_around, _spare) = (_spare, last);
        _around.Clear();
        foreach (var b in batches)
        {
            if (!b.Model.Car || b.Own || small?.Without == b) continue;
            var shift = new Vector3(b.From.X - _now.Origin.X, b.From.Y - _now.Origin.Y, 0);
            for (int g = 0; g < Math.Max(b.Groups.Length, 1); g++)
            {
                var (from, to) = (0, b.Count);
                if (b.Groups.Length > 0)
                {
                    ref readonly var group = ref b.Groups[g];
                    if (Vector3.Distance(group.Center + shift, eye) > group.Radius + near + more) continue;
                    (from, to) = (group.Start, group.Start + group.Count);
                }
                for (int i = from; i < to; i++)
                {
                    if (Vector3.Distance(b.Centers[i] + shift, eye) > b.Radius + near + more) continue;
                    ref readonly var place = ref b.Places[i];
                    var vehicle = new Vehicle(b, i, new Vector3(place.Place.X, place.Place.Y, place.Place.Z) + shift, place.Back, b.Model.Box);
                    bool was = false;
                    foreach (var v in last) was |= v.Batch == b && v.Copy == i;
                    if (vehicle.Holds(eye, was ? near + more : near)) _around.Add(vehicle);
                }
            }
        }
        if (small == null) _aroundMain = _around;
        else _aroundSmall = _around;
    }

    /// <summary>Whether a copy with this middle is such a vehicle, or a wheel or a lamp of one.</summary>
    bool IsAround(Vector3 middle)
    {
        foreach (var v in _around) if (v.Holds(middle, 0)) return true;
        return false;
    }

    /// <summary>The copies of a batch that were found, level by level.</summary>
    [MethodImpl(Fast)]
    int TakeView(Batch b, int at)
    {
        b.FindLevels(_now.PixelsPerMeter / (b.Trees ? 1 : _now.Farther));
        Span<int> next = stackalloc int[CelRenderer.LineBands.Length + 3];
        next.Clear();
        int far = b.Afar == null ? int.MaxValue : b.FarFrom;            // from this level on the copies of its kin, see FarKin
        foreach (var s in b.Sources)
        {
            for (int n = s.Found.Start; n < s.Found.End; n++) if (_band[n] < far) next[_band[n]]++;
            for (int k = 0; k < b.Near.Length; k++) b.Near[k] = Math.Min(b.Near[k], s.Near[k]);
        }
        foreach (var s in b.Afar ?? [])
        {
            for (int n = s.Found.Start; n < s.Found.End; n++) if (_band[n] >= far) next[_band[n]]++;
            for (int k = far; k < b.Near.Length; k++) b.Near[k] = Math.Min(b.Near[k], s.Near[k]);
        }
        for (int k = 0; k < next.Length; k++)
        {
            (b.ViewStart[k], b.ViewCount[k]) = (at, next[k]);
            at += next[k];
            next[k] = b.ViewStart[k];
        }
        foreach (var s in b.Sources) Take(s, next, 0, far);
        foreach (var s in b.Afar ?? []) Take(s, next, far, int.MaxValue);
        return at;
    }

    Batch[]? _roomFor;
    /// <summary>So many of Count are in the lists of outlines: copies that are in the view's list too.</summary>
    internal int Lines { get; private set; }

    /// <summary>For one that draws the outlines of its kin, see LineKin: the copies in view of all of them, level by level. The levels where a model fades come without outlines.</summary>
    [MethodImpl(Fast)]
    int TakeLines(Batch b, int at)
    {
        int levels = CelRenderer.LineBands.Length;
        b.FindLevels(_now.PixelsPerMeter / (b.Trees ? 1 : _now.Farther));
        Span<int> next = stackalloc int[levels];
        next.Clear();
        foreach (var s in b.Outlined!)
            for (int n = s.Found.Start; n < s.Found.End; n++) if (_band[n] < levels) next[_band[n]]++;
        for (int k = 0; k < levels; k++)
        {
            (b.LineStart[k], b.LineCount[k]) = (at, next[k]);
            at += next[k];
            next[k] = b.LineStart[k];
            Lines += b.LineCount[k];
        }
        foreach (var s in b.Outlined)
        {
            var shift = new Vector3(s.From.X - _now.Origin.X, s.From.Y - _now.Origin.Y, 0);
            for (int n = s.Found.Start; n < s.Found.End; n++) if (_band[n] < levels) Places[next[_band[n]]++] = s.Shared(s.Places[_found[n]].By(shift));
        }
        return at;
    }

    /// <summary>Those of its levels from one on and before another.</summary>
    [MethodImpl(Fast)]
    void Take(Batch b, Span<int> next, int from, int before)
    {
        var shift = new Vector3(b.From.X - _now.Origin.X, b.From.Y - _now.Origin.Y, 0);
        for (int n = b.Found.Start; n < b.Found.End; n++)
        {
            if (_band[n] < from || _band[n] >= before) continue;
            ref var place = ref Places[next[_band[n]]++];
            place = b.Shared(b.Places[_found[n]].By(shift));
            if (_band[n] >= CelRenderer.LineBands.Length && !b.Trees) place.Lean = Batch.Boxed(Vector3.Distance(b.Centers[_found[n]] + shift, _now.Eye), b.End(_now.PixelsPerMeter, b.RadiusOf(_found[n])));
            else if (_band[n] >= CelRenderer.LineBands.Length) place.Lean += (Math.Max(Vector3.Distance(b.Centers[_found[n]] + shift, _now.Eye) - b.Radius, 0) * Batch.Counts(place) / CelRenderer.LineBands[CelRenderer.FarBand - 1 + _band[n] - CelRenderer.LineBands.Length] - 1) / Batch.Soft / 2 + .5f;
        }
    }

    /// <summary>The copies of a batch that can throw a shadow in map c.</summary>
    [MethodImpl(Fast)]
    int TakeShadow(Batch b, int c, Vector3 shift, HillMap? hills, int at)
    {
        if (_now.Old?[c] == true) return at;
        float down = b.Caster(c).Down, room = _now.Room(b);
        ref readonly var beam = ref _beams[c];
        if (b.Groups.Length == 0) at = Take(beam, 0, b.Count, false, at);
        foreach (ref readonly var block in b.Blocks.AsSpan())
        {
            if (!beam.Holds(block.Center + shift, block.Radius + room)) continue;
            for (int g = block.Start; g < block.Start + block.Count; g++)
            {
                ref readonly var group = ref b.Groups[g];
                if (!beam.Holds(group.Center + shift, group.Radius + room) || !CelRenderer.AllShadows && hills != null && b.Shaded(g, hills)) continue;
                // a tree never moves out of its group, as a traffic light does that is dark
                at = Take(beam, group.Start, group.Start + group.Count, b.Trees && beam.HoldsAll(group.Center + shift, group.Radius - b.Radius, b.Radius), at);
            }
        }
        return at;

        int Take(in Beam beam, int from, int to, bool all, int at)
        {
            for (int i = from; i < to; i++)
            {
                if (!all && !beam.Holds(b.Centers[i] + shift, b.RadiusOf(i) + room)) continue;
                ref var place = ref Places[at++];
                place = b.Shared(b.Places[i].By(shift));
                if (b.Trees) place.Lean += down;
            }
            return at;
        }
    }

    void FindBeams()
    {
        ByFour(Sides, ref _sides);
        ByFour(_wideSides, ref _wideFour);
        for (int c = 0; c < _now.Maps; c++) _beams[c] = new Beam(_now.Light, _now.Cascades, c, Late(c) ? _wideFour : _sides, Late(c) ? FarMaps.Moves : 0);

        static void ByFour(List<Vector4> sides, ref (Four X, Four Y, Four Z, Four Far)[] into)
        {
            int fours = (sides.Count + 3) / 4;
            if (fours != into.Length) into = new (Four, Four, Four, Four)[fours];
            Array.Fill(into, (Four.Zero, Four.Zero, Four.Zero, Vector128.Create(float.PositiveInfinity)));
            for (int i = 0; i < sides.Count; i++)
            {
                ref var s = ref into[i / 4];
                s = (s.X.WithElement(i % 4, sides[i].X), s.Y.WithElement(i % 4, sides[i].Y), s.Z.WithElement(i % 4, sides[i].Z), s.Far.WithElement(i % 4, sides[i].W));
            }
        }
    }
    readonly Beam[] _beams = new Beam[CelRenderer.CascadeCount];
    (Four X, Four Y, Four Z, Four Far)[] _sides = [], _wideFour = [];                // as Sides, four at a time

    /// <summary>What CelRenderer.Casts says about one of the shadow maps, for many balls.</summary>
    readonly struct Beam(in Matrix light, Vector4[] cascades, int c, (Four X, Four Y, Four Z, Four Far)[] sides, float moves)
    {
        readonly Four _a = Vector128.Create(light.M11, light.M12, light.M13, 0), _b = Vector128.Create(light.M21, light.M22, light.M23, 0), _c = Vector128.Create(light.M31, light.M32, light.M33, 0), _d = Vector128.Create(light.M41, light.M42, light.M43, 0);
        readonly Vector4 _own = cascades[c], _sharper = c == 0 ? default : cascades[c == CelRenderer.CascadeCount - 1 ? c - 2 : c - 1];
        readonly float _half = .5f / cascades[c].Z, _inside = c == 0 ? float.NegativeInfinity : .49f / cascades[c == CelRenderer.CascadeCount - 1 ? c - 2 : c - 1].Z - moves;
        readonly (Four X, Four Y, Four Z, Four Far)[] _sides = sides;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Holds(Vector3 p, float radius)
        {
            var at = p.X * _a + p.Y * _b + p.Z * _c + _d;
            float u = at.GetElement(0), v = at.GetElement(1);
            radius += 4 * _own.W;                                       // the filter reaches a few texels
            float half = _half + radius, inside = _inside - radius;
            if (MathF.Abs(u - _own.X) > half || MathF.Abs(v - _own.Y) > half) return false;
            if (MathF.Abs(u - _sharper.X) < inside && MathF.Abs(v - _sharper.Y) < inside) return false;
            Four us = Vector128.Create(u), vs = Vector128.Create(v), ds = Vector128.Create(at.GetElement(2) * CelRenderer.DepthRange - CelRenderer.Deeper * _own.W), more = Vector128.Create(radius);
            foreach (ref readonly var s in _sides.AsSpan()) if (Vector128.GreaterThanAny(s.X * us + s.Y * vs + s.Z * ds, s.Far + more)) return false;
            return true;
        }

        /// <summary>Whether it surely holds every ball of this radius whose middle is no farther than around from p.</summary>
        public bool HoldsAll(Vector3 p, float around, float radius)
        {
            around += .05f + around * 1e-4f;                            // for rounding
            var at = p.X * _a + p.Y * _b + p.Z * _c + _d;
            float u = at.GetElement(0), v = at.GetElement(1);
            radius += 4 * _own.W;
            float half = _half + radius - around, inside = _inside - radius + around;
            if (MathF.Abs(u - _own.X) > half || MathF.Abs(v - _own.Y) > half) return false;
            if (MathF.Abs(u - _sharper.X) < inside && MathF.Abs(v - _sharper.Y) < inside) return false;
            Four us = Vector128.Create(u), vs = Vector128.Create(v), ds = Vector128.Create(at.GetElement(2) * CelRenderer.DepthRange - CelRenderer.Deeper * _own.W), more = Vector128.Create(radius - around);
            foreach (ref readonly var s in _sides.AsSpan()) if (Vector128.GreaterThanAny(s.X * us + s.Y * vs + s.Z * ds, s.Far + more)) return false;
            return true;
        }
    }

    /// <summary>The six sides of the view, four at a time. The same answers as those of BoundingFrustum about a ball.</summary>
    readonly struct Planes
    {
        readonly Four _x0, _y0, _z0, _d0, _x1, _y1, _z1, _d1;
        public Planes(BoundingFrustum of)
        {
            Plane a = of.Near, b = of.Far, c = of.Left, d = of.Right, e = of.Top, f = of.Bottom;
            (_x0, _y0, _z0, _d0) = (Vector128.Create(a.Normal.X, b.Normal.X, c.Normal.X, d.Normal.X), Vector128.Create(a.Normal.Y, b.Normal.Y, c.Normal.Y, d.Normal.Y), Vector128.Create(a.Normal.Z, b.Normal.Z, c.Normal.Z, d.Normal.Z), Vector128.Create(a.D, b.D, c.D, d.D));
            (_x1, _y1, _z1, _d1) = (Vector128.Create(e.Normal.X, f.Normal.X, e.Normal.X, f.Normal.X), Vector128.Create(e.Normal.Y, f.Normal.Y, e.Normal.Y, f.Normal.Y), Vector128.Create(e.Normal.Z, f.Normal.Z, e.Normal.Z, f.Normal.Z), Vector128.Create(e.D, f.D, e.D, f.D));
        }

        /// <summary>A ball that is all outside of one side.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Misses(Vector3 p, float radius)
        {
            Four x = Vector128.Create(p.X), y = Vector128.Create(p.Y), z = Vector128.Create(p.Z), r = Vector128.Create(radius);
            return Vector128.GreaterThanAny(_x0 * x + _y0 * y + _z0 * z + _d0, r) || Vector128.GreaterThanAny(_x1 * x + _y1 * y + _z1 * z + _d1, r);
        }

        /// <summary>A ball that is all inside.</summary>
        public bool Holds(Vector3 p, float radius)
        {
            Four x = Vector128.Create(p.X), y = Vector128.Create(p.Y), z = Vector128.Create(p.Z), r = Vector128.Create(-radius);
            return Vector128.LessThanAll(_x0 * x + _y0 * y + _z0 * z + _d0, r) && Vector128.LessThanAll(_x1 * x + _y1 * y + _z1 * z + _d1, r);
        }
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
    [MethodImpl(Fast)]
    void LeaveOutHidden(Batch[] batches, Vector3 eye)
    {
        const int Many = 8;
        if (_hidden.Open) return;
        foreach (var b in batches)
        {
            var shift = new Vector3(b.From.X - _now.Origin.X, b.From.Y - _now.Origin.Y, 0);
            int kept = b.Found.Start, g = 0;
            var box = b.Box;
            var room = new Vector3(_now.Room(b));
            Vector3 boxMiddle = (box.Min + box.Max) / 2, boxHalf = (box.Max - box.Min) / 2;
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
                    hides = _hidden.Hides(new Vector3(place.Place.X, place.Place.Y, place.Place.Z) + shift + middle, half + room);
                }
                else if (b.Model.Lower.Length > 0) hides = _hidden.Hides(b.Model.Of(place).Box, place.By(shift));
                else hides = _hidden.Hides(boxMiddle, boxHalf, place, shift);
                if (!hides) (_found[kept], _band[kept++]) = (_found[n], _band[n]);
            }
            b.Found.End = kept;
        }
    }
}
