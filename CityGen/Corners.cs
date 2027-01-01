namespace CityGen;

/// <summary>
/// The corners where a street of a grown town meets another at an angle. The last house there shows its side wall, and in front of it lies a triangle
/// that is no lot. The wall gets a shop or a billboard, and the triangle machines, a tree or a small shrine.
/// </summary>
public sealed partial class CityBuilder
{
    /// <summary>End: -1 or 1, the end of the lot at the crossing, as the road counts.</summary>
    readonly List<(Lot Lot, int End, double Back, Layout.Section Section)> _angled = new();

    /// <summary>Whether another street leaves at an angle on this side, right after a stretch that ends at u.</summary>
    bool Angled(Road r, int side, double u) => _crossings[r].Exists(c => Leaves(c, side) && Math.Abs(u - c.U) < c.Edge + 6 && c.Edge - c.Other.Half - c.Other.Walk >= .5);

    void FillCorners()
    {
        if (_angled.Count == 0) return;
        const double widest = 11, step = .5;
        var taken = new Nearby(Corridors().Concat(_taken), 0);
        foreach (var (lot, end, back, house) in _angled)
        {
            var (r, side, k) = (lot.Road, lot.Side, Along(lot.Road, lot.Side));
            int c = end * k;                                            // to the building's own left (-1) or right (1)
            double half = lot.Width / 2, deep = lot.Use.Depth;
            Plot Land(double x0, double x1, double y0, double y1) => Ground(r, side, lot.At, lot.At + end * x0, lot.At + end * x1, r.Front + y0, r.Front + y1, back);
            // how much is free beside the lot, from its front to its back
            double Row(int i)
            {
                double x = 0;
                while (x < widest && Untouched(taken, Land(half + .05, half + x + .25, i * step, (i + 1) * step), 0)) x += .25;
                return x;
            }
            var room = Enumerable.Range(0, (int)(deep / step)).Select(Row).ToArray();
            // to: the rows that count. Those behind the back of the lot are looked at only for what is to stand there
            double Free(double y0, double y1, int to = 0) => Enumerable.Range(0, Math.Max(to, room.Length)).Where(i => (i + 1) * step > y0 && i * step < y1).Select(i => i < room.Length ? room[i] : Row(i)).DefaultIfEmpty(0).Min();
            if (room.Max() < .75) continue;

            var s = _layout.Add($"corner {lot.Id}");
            var dice = Roll(s.Title);
            void P(string name, double beside, double ly, double z = 0, int turn = 0, params string[] paint) => Put(s, r, side, lot.At, r.Front + .05 + back, name, c * beside, ly, z, turn, paint);
            string type = lot.Use.Type.Split('_')[0];
            var shop = house.Pieces.Find(p => p.Name.StartsWith("shop_"));
            double wall = Catalog.Width(lot.Use.Type) / 2, open = 0;    // of the side wall, how much is behind a shop front
            if (type == "zakkyo" && shop != null)
            {
                if (Free(4.5 - wall, 4.5 + wall) >= .25) open = 4.5 + wall;
                if (open > 0) P(shop.Name, wall, 4.5, 0, c * 90);
                var tower = house.Pieces.Find(p => p.Name.StartsWith("zakkyo_"));
                var (word, ground, ink) = Boards[dice.Below("board", 2) * 5];
                if (tower != null && int.Parse(tower.Name.Split('x')[1]) >= 4 && Free(0, deep) >= .5) P($"board_80_52_{word}", wall + .1, 4.5, 7.6, c * 90, ground, ink);
            }

            int wide = Array.IndexOf(room, room.Max());
            double most = room[wide], middle = Math.Clamp((wide + .5) * step, 1.5, deep - 1.5);
            bool green = type != "zakkyo" && type != "ramen" && most >= 3 && dice.Chance("green", .5);
            if (!green)
                for (int i = 0; i < room.Length; i++)
                    s.Marks.Add(Mark.On("pave_sidewalk", Land(half - .05, half + room[i] + .6, i * step, (i + 1) * step)));      // a little under the sidewalk, so that no grass shows between
            if (green && Free(middle - .6, middle + .6) >= 2.2) P("hokora", half + .6, middle, 0, c * 90);
            else if (open == 0)
                foreach (double y in new[] { 2.0, 4.0, 6.0, 8.0 })
                {
                    // the second machine of a lot that isn't deep stands behind its back, where the yard of another street can be
                    if (Free(y - .6, y + 1.8, (int)Math.Ceiling((y + 1.8) / step)) < 1.3) continue;
                    foreach (int i in new[] { 0, 1 }) P(i == 0 ? "vending_red" : "vending_blue", half + .1, y + i * 1.2, 0, c * 90);
                    break;
                }
            // a tree would hide the door of a landmark across the street
            var (tx, ty) = r.At(lot.At + end * (half + most - 1.3), side * (r.Front + back + middle));
            bool hides = _plan.Landmarks.Exists(m => m.Road.At(m.At, m.Side * m.Road.Front) is var (dx, dy) && Math.Abs(dx - tx) + Math.Abs(dy - ty) < 24 && (m.Road != r || m.Side != side));
            if (most >= 3.5 && !hides) P($"tree_{dice.Of("tree", 1, 2)}_7", half + most - 1.3, middle, 0, dice.Below("turn", 4) * 90, dice.Chance("cherry", .5) ? "blossom" : "leaf");
            if (green) for (int i = 0; i < 4; i++) P(dice.Of($"plant {i}", "shrub", "flowers_pink_white", "flowers_white_yellow"), half + .8 + (most - 1.6) * dice.Unit($"x {i}"), middle + (i % 2 == 0 ? -1.2 : 1.2), 0, dice.Below($"turn {i}", 360));
            // the last house of the other street stands at the same triangle, and doesn't fill it again
            var filled = Land(half, half + most, Math.Max(middle - 1.5, 0), middle + 1.5);
            _taken.Add(filled);
            taken.Add(filled);
        }
    }
}
