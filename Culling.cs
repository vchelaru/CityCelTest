using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>What culling has to know about a picture. Light: the world as the sun sees it. Cascades: see CelRenderer.FitCascades. Maps: how many of them are in use. Origin: the point of the world that all of it counts from.</summary>
readonly record struct Sights(Matrix ViewProjection, Vector3 Eye, float PixelsPerMeter, float Aspect, System.Numerics.Vector2 Origin, Matrix Light, Vector3 Sun, Vector4[] Cascades, int Maps, bool Night);

/// <summary>Picks what is drawn: in the picture, and in each of the shadow maps. It needs no graphics card.</summary>
sealed class Culling
{
    /// <summary>The copies to draw, so many of them. Which belong to a batch: ViewStart, ViewCount, ShadowStart and ShadowCount there.</summary>
    public Copy[] Places { get; private set; } = [];
    public int Count { get; private set; }
    /// <summary>The closest surface in the picture, in meters ahead.</summary>
    public float Closest { get; private set; }
    public readonly BoundingFrustum View = new(Matrix.Identity);
    /// <summary>Of the view along the sunbeams: where away from it, and how far out.</summary>
    public readonly List<Vector3> Sides = new();
    Sights _now;
    int[] _found = [];                       // the copies in view, batch by batch, and their level of detail
    byte[] _band = [];
    readonly Occlusion _hidden = new();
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
                float last = Math.Min(b.Radius * pixelsPerMeter / smallest, small != null && (b.Tinted is Tinted.City or Tinted.Lamp) ? small.Reach : float.MaxValue);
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
                        float d = Math.Max(Vector3.Distance(center, eye) - b.Radius, 0);
                        if (d > last || !whole && View.Contains(new BoundingSphere(center, b.Radius)) == ContainmentType.Disjoint) continue;
                        if (d < Closest * wide) Closest = b.Model.Closest(b.Places[i].By(shift), eye, viewProjection, Closest);
                        int k = 0;
                        float counts = b.Trees ? Math.Min(d * Batch.Counts(b.Places[i]), Batch.Farthermost) : d;
                        if (b.Small && counts > CelRenderer.LineBands[CelRenderer.FarBand] * (1 + Batch.Soft)) continue;
                        while (counts >= CelRenderer.LineBands[k]) k++;
                        for (int c = 0; c < 2 && b.Trees && b.Far != null; c++)
                            if (Math.Abs(counts / CelRenderer.LineBands[CelRenderer.FarBand - 1 + c] - 1) < Batch.Soft && (c == 0 || b.Farthest != null || b.Small)) k = CelRenderer.LineBands.Length + c;
                        (_found[all], _band[all++]) = (i, (byte)k);
                    }
                }
                b.Found.End = all;
            }
        }
        LeaveOutHidden(batches, eye);
        View.GetCorners(_ends);
        _ends[3] = eye;                                                 // and the far corners come after it
        CelRenderer.Outline(_ends.AsSpan(3), _now.Light, Sides);

        // ---- what is drawn: the copies of the view band by band, then those of each cascade
        Span<int> count = stackalloc int[CelRenderer.LineBands.Length + 2];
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
                if (_band[n] >= CelRenderer.LineBands.Length) place.Lean = (Math.Max(Vector3.Distance(b.Centers[_found[n]] + shift, eye) - b.Radius, 0) * Batch.Counts(place) / CelRenderer.LineBands[CelRenderer.FarBand - 1 + _band[n] - CelRenderer.LineBands.Length] - 1) / Batch.Soft / 2 + .5f;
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
                        if (CelRenderer.Casts(Vector3.Transform(b.Centers[i] + shift, _now.Light), b.Radius, _now.Cascades, c, Sides))
                        {
                            Places[at] = b.Places[i].By(shift);
                            if (b.Trees) Places[at].Lean = down;
                            at++;
                        }
                }
                b.ShadowCount[c] = at - b.ShadowStart[c];
                if (b.Model.Sections.Length == 0 || b.ShadowCount[c] == 0) continue;
                b.FindShadowRuns(c, shift, _now.Light, _now.Cascades, Sides);
                Places[at - 1] = Places[at - 1].By(-_now.Sun * Batch.SetLand);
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
                if (Vector3.Distance(b.Centers[_found[n]] + shift, eye) * large < b.Radius * pixelsPerMeter) _hidden.Add(b.At(Math.Min(_band[n], CelRenderer.LineBands.Length - 1)).Walls, b.Places[_found[n]].By(shift));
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
            var box = b.Box;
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
                    hides = _hidden.Hides(new Vector3(place.Place.X, place.Place.Y, place.Place.Z) + shift + middle, half);
                }
                else hides = _hidden.Hides(boxMiddle, boxHalf, place, shift);
                if (!hides) (_found[kept], _band[kept++]) = (_found[n], _band[n]);
            }
            b.Found.End = kept;
        }
    }
}
