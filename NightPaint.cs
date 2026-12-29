using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>
/// Finds in a model what shines at night, by the colors of the palette, and writes the kind into the alpha of the shadow color (nothing by day reads it, except that
/// below 128 means moving stripes) and a number for each window into that of the middle color. So the models needn't be exported again.
/// </summary>
static class NightPaint
{
    const byte Window = 240, Wide = 236, Glass = 232, Shop = 224, Plate = 210, Tail = 208, Head = 200;
    /// <summary>It shines in its own color.</summary>
    public const byte Sign = 216;
    /// <summary>Rock, whose faces only look turned: light from a car lies on it as on a flat wall.</summary>
    public const byte Flat = 150;
    static readonly Color Dark = new(0x4C, 0x7C, 0x8C), Bright = new(0xD4, 0xF4, 0xEC), Red = new(0xFF, 0x5A, 0x4C), White = new(0xFF, 0xFF, 0xFF), Paint = new(0xF8, 0xFC, 0xF4), Vermilion = new(0xFF, 0x74, 0x48);
    /// <summary>Red, teal, yellow, orange, pink, blue, green, indigo, vermilion: of signs.</summary>
    static readonly HashSet<uint> Signs = new[] { "FF7468", "54DCC4", "FFDC5C", "FFAC54", "FFB8D0", "5CA0F4", "5CCC6C", "4C64B0", "FF7448" }
        .Select(h => new Color(Convert.ToInt32(h[..2], 16), Convert.ToInt32(h[2..4], 16), Convert.ToInt32(h[4..], 16)).PackedValue).ToHashSet();
    static readonly HashSet<string> Shops = ["shop", "zakkyo", "ramen", "konbini", "office", "pencil", "depato", "bathhouse", "station", "ryokan", "trade"];

    /// <summary>For each model where its windows are, one point for each room behind them. For the points of faraway towns.</summary>
    public static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Vector3[]> Rooms = new();

    static bool Is(SolidVertex v, Color c) => v.Light.R == c.R && v.Light.G == c.G && v.Light.B == c.B;

    public static void Tag(string name, SolidVertex[] v, int[] ix)
    {
        if (!Night.On) return;
        string kind = name.Replace("far_", "").Split('_')[0];
        if (kind is "tree" or "crown" or "grove" or "woods" or "mountain" or "cumulus" or "clouds" or "hill" or "torii") return;
        bool car = kind is "carbody" or "truckbody" or "taxibody" or "car" or "truck" or "taxi", lit = kind.EndsWith("body"), board = kind is "blade" or "board" or "booth", shop = Shops.Contains(kind);
        // what hangs together
        var parent = new int[v.Length];
        var spots = new Dictionary<Vector3, int>(v.Length);
        for (int i = 0; i < v.Length; i++) parent[i] = spots.TryAdd(v[i].Position, i) ? i : spots[v[i].Position];
        int Find(int a) { while (parent[a] != a) a = parent[a] = parent[parent[a]]; return a; }
        bool Pane(SolidVertex c) => c.Light.A == 0 || Is(c, Dark) || Is(c, Bright);
        for (int i = 0; i < ix.Length; i += 3)
            if (Pane(v[ix[i]])) (parent[Find(ix[i])], parent[Find(ix[i + 1])]) = (Find(ix[i + 1]), Find(ix[i + 2]));
        var same = new Dictionary<int, int>();
        int Whole(int a) { while (same.TryGetValue(a, out int b) && b != a) a = b; return a; }
        var boxes = new Dictionary<int, (Vector3 Min, Vector3 Max)>();
        for (int i = 0; i < v.Length; i++)
            if (Pane(v[i])) { int r = Find(i); var p = v[i].Position; boxes[r] = boxes.TryGetValue(r, out var b) ? (Vector3.Min(b.Min, p), Vector3.Max(b.Max, p)) : (p, p); }
        // panes that cut into each other are one, or the lit and the dark one flicker
        var order = boxes.OrderBy(b => b.Value.Min.X).ToArray();
        for (int i = 0; i < order.Length; i++)
            for (int k = i + 1; k < order.Length && order[k].Value.Min.X < order[i].Value.Max.X; k++)
            {
                var (p, q) = (order[i].Value, order[k].Value);
                if (Math.Min(p.Max.Y, q.Max.Y) - Math.Max(p.Min.Y, q.Min.Y) > .003f && Math.Min(p.Max.Z, q.Max.Z) - Math.Max(p.Min.Z, q.Min.Z) > .003f) same[Whole(order[k].Key)] = Whole(order[i].Key);
            }
        var number = new Dictionary<int, byte>();
        for (int i = 0; i < v.Length; i++)
        {
            ref var c = ref v[i];
            if (c.Shade.A < 128) continue;
            var n = c.Normal.ToVector4();
            bool upright = MathF.Abs(n.Z) < .3f, flat = c.Light == c.Mid && c.Mid == c.Shade;
            if (car)
            {
                if (lit && Is(c, Red) && n.X < -.5f) c.Shade.A = Tail;
                else if (lit && n.X < -.5f && Is(c, White) && c.Mid.R == 0xE2) c.Shade.A = Plate;
                else if (lit && n.X > .5f && c.Position.X > 1.2f && Is(c, White) && c.Mid.R == 0xDC) c.Shade.A = Head;
            }
            else if (Pane(c))
            {
                int r = Find(i);
                if (!number.TryGetValue(Whole(r), out byte k)) number[Whole(r)] = k = (byte)(5 + number.Count * 37 % 249);
                c.Mid.A = k;
                var size = boxes[r].Max - boxes[r].Min;
                bool ground = boxes[r].Min.Z < 1.2f;
                c.Shade.A = Is(c, Bright) || shop && ground ? Shop : size.Z > 4 ? Glass : Math.Max(size.X, size.Y) > 3.2f ? Wide : Window;
            }
            else if (board) { if (upright && (c.Mid.A < 4 || Signs.Contains(c.Light.PackedValue) || Is(c, White) || Is(c, Paint))) c.Shade.A = Sign; }
            else if (kind == "vending") { if (n.Y < -.9f) c.Shade.A = Sign; }
            else if (flat && c.Light.R + c.Light.G + c.Light.B > 380 && c.Light != Color.White && kind is "light" or "radiotower") c.Shade.A = Sign;
            else if (shop && n.Y < -.9f && c.Position.Z > 1.8f && Signs.Contains(c.Light.PackedValue)) c.Shade.A = Sign;
        }
        if (car) return;
        // each side of each pane
        var panes = new Dictionary<(int, int, int), (Vector3 Min, Vector3 Max, Vector3 Out)>();
        for (int i = 0; i < v.Length; i++)
        {
            if (v[i].Shade.A is not (Window or Wide or Glass)) continue;
            var n = v[i].Normal.ToVector4();
            if (MathF.Abs(n.Z) > .3f) continue;
            var key = (Find(i), (int)MathF.Round(n.X * 2), (int)MathF.Round(n.Y * 2));
            var p = v[i].Position;
            panes[key] = panes.TryGetValue(key, out var b) ? (Vector3.Min(b.Min, p), Vector3.Max(b.Max, p), b.Out) : (p, p, new(n.X, n.Y, 0));
        }
        var rooms = new List<Vector3>();
        foreach (var (min, max, way) in panes.Values)
        {
            int along = Math.Max((int)(new Vector2(max.X - min.X, max.Y - min.Y).Length() / 3), 1), up = Math.Max((int)((max.Z - min.Z) / 3.4f), 1);
            // the pane's diagonal from above: up or down in y, by the way that it faces
            bool falls = way.X * way.Y > 0;
            for (int a = 0; a < along; a++)
                for (int b = 0; b < up; b++)
                {
                    float s = (a + .5f) / along;
                    rooms.Add(new Vector3(MathHelper.Lerp(min.X, max.X, s), MathHelper.Lerp(min.Y, max.Y, falls ? 1 - s : s), MathHelper.Lerp(min.Z, max.Z, (b + .5f) / up)) + way * .3f);
                }
        }
        Rooms[name] = rooms.ToArray();
    }
}
