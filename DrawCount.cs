using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>How many draws a picture would take, from the culling alone. It goes through the batches as CelRenderer.Draw does. No graphics.</summary>
static class DrawCount
{
    static readonly float[] Splits = [CelRenderer.Near, 9, 42, 130, 420];

    /// <summary>What culling needs for a picture of the game at 14:00, 1280 x 720. The far shadow maps lie a little differently, because they move in whole texels in the game.</summary>
    public static Sights Look(Vector3 eye, Vector3 target, System.Numerics.Vector2 origin, double hour = 14)
    {
        const float aspect = 16 / 9f;
        var view = Matrix.CreateLookAt(eye, target, Vector3.UnitZ);
        var projection = Matrix.CreatePerspectiveFieldOfView(2 * MathF.Atan(CameraAim.Lens / aspect), aspect, CelRenderer.Near, 20000);
        var sun = Daylight.SunPath.Light(hour);
        var light = Matrix.CreateTranslation(-eye) * CelRenderer.LightSpace(sun);
        var cascades = new Vector4[CelRenderer.CascadeCount];
        float tx = 1 / projection.M11, ty = 1 / projection.M22, k = tx * tx + ty * ty;
        var ahead = Vector3.Normalize(target - eye);
        for (int c = 0; c < cascades.Length; c++)
        {
            float n = Splits[c], f = Splits[c + 1], mid = Math.Min((n + f) * (1 + k) / 2, f);
            float width = 2.08f * MathF.Sqrt(Math.Max((f - mid) * (f - mid) + f * f * k, (mid - n) * (mid - n) + n * n * k));
            var middle = Vector3.Transform(eye + ahead * mid, light);
            cascades[c] = new(middle.X, middle.Y, 1 / width, width / 2048);
        }
        return new(view * projection, eye, projection.M22 * 360, aspect, origin, light, sun, cascades, cascades.Length, false);
    }

    /// <summary>After Culling.Find for the same view. Of the two far shadow maps only the one with more draws counts, because they take turns.</summary>
    public static int Of(Batch[] batches, in Sights now)
    {
        int draws = 1, late = 0;                                        // the sky
        for (int c = 0; c < now.Maps; c++)
        {
            int map = 0;
            foreach (var b in batches)
            {
                if (!b.CastsShadow || c >= b.ShadowMaps || b.ShadowCount[c] == 0) continue;
                var model = b.Caster(c).Model;
                map += model.Sections.Length > 0 ? b.ShadowRuns[c].Count : model.CastersFrom(now.Cascades[c].W) > 0 ? 1 : 0;
            }
            if (FarMaps.Has(c)) late = Math.Max(late, map);
            else draws += map;
        }
        draws += late;
        const int levels = 6;
        foreach (var b in batches)
        {
            if (b.Full > 0)
            {
                // the trees of all squares far away with one model are two draws, see WoodsDraws
                if (b.Shown == 0) continue;
                if (WoodsDraws.Apart) { draws += (b.Round > 0 ? 1 : 0) + (b.Shown > b.Round ? 1 : 0); continue; }
                bool round = false, plain = false, first = true;
                foreach (var o in batches)
                {
                    if (o.Full == 0 || o.Shown == 0 || !WoodsDraws.Same(o, b)) continue;
                    if (first && o != b) break;
                    (first, round, plain) = (false, round || o.Round > 0, plain || o.Shown > o.Round);
                }
                draws += first ? 0 : (round ? 1 : 0) + (plain ? 1 : 0);
                continue;
            }
            if (b.Found.Start == b.Found.End && (b.Afar == null || !Array.Exists(b.Afar, Found)) && (b.Outlined == null || !Array.Exists(b.Outlined, Found))) continue;
            // the solid parts, the glass, and the outlines, of cars twice more
            draws += Levels(b, b.LodTriangles, m => 1);
            if (b.Model.Reflections != b.Model.Triangles) draws += Levels(b, b.LodReflections, m => 1);
            // one draw for the levels of a model whose edges CelRenderer.LinesUntil joins
            // and of its kin, see LineKin
            var copies = b.Outlined == null ? b.ViewCount : b.LineCount;
            for (int k = 0; k < levels && b.Outlined is not { Length: 0 };)
            {
                if (copies[k] == 0) { k++; continue; }
                int first = k, end = k + 1;
                while (end < levels && b.At(end) == b.At(first)) end++;
                k = CelRenderer.LinesUntil(b.LodEdges, copies, first, end);
                if (b.At(first).Outlines > 0 && b.LodEdges[first] > 0) draws += b.Model.Car ? 3 : 1;
            }
            // what changes to a simpler model: the one that goes and the one that comes
            for (int c = 0; c < 3; c++)
                if (b.ViewCount[levels + c] > 0) draws += c == 1 && (b.Small || !b.Trees) ? 1 : 2;
            if (!b.Trees && b.ViewCount[^2] > 0 && b.At(levels - 1).Outlines > 0) draws++;
        }
        return draws;

        static bool Found(Batch b) => b.Found.Start < b.Found.End;

        static int Levels(Batch b, int[] size, Func<CelModel, int> each)
        {
            int draws = 0;
            for (int k = 0; k < levels;)
            {
                int n = 0, first = k;
                for (; k < levels && b.At(k) == b.At(first) && size[k] == size[first]; k++) n += b.ViewCount[k];
                if (n == 0 || size[first] == 0) continue;
                draws += b.At(first).Sections.Length > 0 ? b.Runs.Count : each(b.At(first));
            }
            return draws;
        }
    }
}
