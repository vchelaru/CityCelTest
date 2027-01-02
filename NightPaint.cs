using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>
/// Finds in a model what shines at night, by its materials, and writes the kind into the alpha of the shadow color (nothing by day reads it, except that
/// up to 130 means a reflection) and a number for each window into that of the middle color.
/// </summary>
static class NightPaint
{
    const byte Window = 240, Wide = 236, Glass = 232, Shop = 224, Plate = 210, Tail = 208, Head = 200;
    /// <summary>It shines in its own color.</summary>
    public const byte Sign = 216;
    /// <summary>Rock, whose faces only look turned: light from a car lies on it as on a flat wall.</summary>
    public const byte Flat = 150;
    /// <summary>The materials of what is lit from inside at night: a model without any of them has no window that a quest could light.</summary>
    public static readonly string[] Panes = ["glassdark", "glass", "towerglass"];
    static readonly string[] Signs = ["red", "teal", "yellow", "orange", "pink", "blue", "green", "indigo", "vermilion", "sunny"];
    static readonly HashSet<string> Shops = ["shop", "zakkyo", "ramen", "konbini", "office", "pencil", "depato", "bathhouse", "station", "mainstation", "ryokan", "sangai", "tsumairi", "hiraya", "kurashop", "trade", "gasstand", "diner", "supermarket", "okeya", "kajiya", "tateguya", "somemonoya", "zaimokuya", "grandinn", "factory"];
    /// <summary>With lamps in what is high up on them, on every side: a canopy, a sign on a pole, an arch.</summary>
    static readonly HashSet<string> Roadside = ["gasstand", "diner", "supermarket", "arch"];

    /// <summary>For each model where its windows are, one point for each room behind them. For the points of faraway towns.</summary>
    public static readonly System.Collections.Concurrent.ConcurrentDictionary<string, Vector3[]> Rooms = new();

    /// <summary>
    /// The rooms of a model, whether the game has loaded it or not: what shines in a town far away must not depend on where the player has been.
    /// Reads the file of a model that nobody has drawn yet.
    /// </summary>
    public static Vector3[] RoomsOf(string name, Palette palette)
    {
        if (!Rooms.ContainsKey(name)) Tag(name, new MeshFile(CityFiles.Model(name), palette));
        return Rooms.GetValueOrDefault(name, []);
    }

    public static void Tag(string name, MeshFile file)
    {
        if (!Night.On) return;
        var (v, ix, of) = (file.Corners, file.Index, file.Of);
        string kind = name.Replace("far_", "").Split('_')[0];
        if (kind is "tree" or "crown" or "grove" or "woods" or "mountain" or "cumulus" or "clouds" or "hill" or "torii") return;
        bool car = kind is "carbody" or "truckbody" or "taxibody" or "car" or "truck" or "taxi", lit = kind.EndsWith("body"), board = kind is "blade" or "board" or "booth", shop = Shops.Contains(kind);
        // what hangs together
        var parent = new int[v.Length];
        var spots = new Dictionary<Vector3, int>(v.Length);
        for (int i = 0; i < v.Length; i++) parent[i] = spots.TryAdd(v[i].Position, i) ? i : spots[v[i].Position];
        int Find(int a) { while (parent[a] != a) a = parent[a] = parent[parent[a]]; return a; }
        bool[] panes = file.Are(Panes), signs = file.Are(Signs), onBoard = file.Are([.. Signs, "white", "chrome", "paint"]);
        bool Pane(int i) => panes[of[i]];
        for (int i = 0; i < ix.Length; i += 3)
            if (Pane(ix[i])) (parent[Find(ix[i])], parent[Find(ix[i + 1])]) = (Find(ix[i + 1]), Find(ix[i + 2]));
        var same = new Dictionary<int, int>();
        int Whole(int a) { while (same.TryGetValue(a, out int b) && b != a) a = b; return a; }
        var boxes = new Dictionary<int, (Vector3 Min, Vector3 Max)>();
        for (int i = 0; i < v.Length; i++)
            if (Pane(i)) { int r = Find(i); var p = v[i].Position; boxes[r] = boxes.TryGetValue(r, out var b) ? (Vector3.Min(b.Min, p), Vector3.Max(b.Max, p)) : (p, p); }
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
            if (Palette.IsReflection(c)) continue;
            var n = c.Normal.ToVector4();
            string material = file.Materials[of[i]];
            if (car)
            {
                if (lit && material == "taillamp") c.Shade.A = Tail;
                else if (lit && n.X < -.5f && material == "plate") c.Shade.A = Plate;
                else if (lit && material == "headlamp") c.Shade.A = Head;
            }
            else if (Pane(i))
            {
                int r = Find(i);
                if (!number.TryGetValue(Whole(r), out byte k)) number[Whole(r)] = k = (byte)(5 + number.Count * 37 % 249);
                c.Mid.A = k;
                var size = boxes[r].Max - boxes[r].Min;
                bool ground = boxes[r].Min.Z < 1.2f;
                c.Shade.A = material == "glass" || shop && ground ? Shop : size.Z > 4 ? Glass : Math.Max(size.X, size.Y) > 3.2f ? Wide : Window;
            }
            else if (material == "lamplight") c.Shade.A = Sign;
            else if (kind == "lettering") { if (material == "yellow") c.Shade.A = Sign; }       // dark letters stand on a board without lamps
            else if (board) { if (MathF.Abs(n.Z) < .3f && (c.Mid.A < 4 || onBoard[of[i]])) c.Shade.A = Sign; }
            else if (Roadside.Contains(kind) && c.Position.Z > 4.6f && MathF.Abs(n.Z) < .3f && (c.Mid.A < 4 || signs[of[i]] || material == "white")) c.Shade.A = Sign;
            else if (kind == "castle") { if (material == "white") c.Shade.A = Sign; }      // floodlights
            else if (kind == "radiotower") { if (material is "vermilion" or "white") c.Shade.A = Sign; }      // floodlights too: it is the goal of a drive
            else if (kind == "vending") { if (n.Y < -.9f && name != "vending_battered" && name != "vending_wrecked") c.Shade.A = Sign; }
            else if (kind == "light" && material is "sig_blue" or "sig_yellow" or "sig_red") c.Shade.A = Sign;
            else if (shop && n.Y < -.9f && c.Position.Z > 1.8f && signs[of[i]]) c.Shade.A = Sign;
        }
        if (car) return;
        // a blade of grass stands, and has the normal of the ground under it so that the sun lights it as that: light from a car lies on it as on rock, or all above the lamps stayed dark
        for (int i = 0; i < ix.Length; i += 3)
        {
            var face = Vector3.Cross(v[ix[i + 1]].Position - v[ix[i]].Position, v[ix[i + 2]].Position - v[ix[i]].Position);
            if (MathF.Abs(face.Z) > .98f * face.Length()) continue;
            for (int k = i; k < i + 3; k++)
                if (v[ix[k]].Normal.ToVector4().Z > .999f && !Palette.IsReflection(v[ix[k]])) v[ix[k]].Shade.A = Flat;
        }
        var sides = new Dictionary<(int, int, int), (Vector3 Min, Vector3 Max, Vector3 Out)>();
        for (int i = 0; i < v.Length; i++)
        {
            if (v[i].Shade.A is not (Window or Wide or Glass)) continue;
            var n = v[i].Normal.ToVector4();
            if (MathF.Abs(n.Z) > .3f) continue;
            var key = (Find(i), (int)MathF.Round(n.X * 2), (int)MathF.Round(n.Y * 2));
            var p = v[i].Position;
            sides[key] = sides.TryGetValue(key, out var b) ? (Vector3.Min(b.Min, p), Vector3.Max(b.Max, p), b.Out) : (p, p, new(n.X, n.Y, 0));
        }
        var rooms = new List<Vector3>();
        foreach (var (min, max, way) in sides.Values)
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
