namespace CityGen;

/// <summary>
/// A stretch of a street that is too short for any building. It is closed as a garden is: a wall, a fence or a hedge in the line of the houses and a small tree
/// behind it, and a long one now and then a bench with pots or flowers. Where the street has a sidewalk and a house stands beside it, one vending machine can stand in the wall, and never more than one.
/// All of it is put when every lot has its place, and each piece is left out where something is.
/// </summary>
public sealed partial class CityBuilder
{
    readonly List<(Layout.Section Section, Road Road, int Side, double A, double B, Zone Area)> _short = new();

    const double MachineRoom = 3;                                                 // m: a shorter stretch has no machine
    const double TreeRoom = 2.5;
    const double Varied = 5;                                                      // m: from here on it can hold something more

    void CloseShort()
    {
        if (_short.Count == 0) return;
        var taken = new Nearby(Corridors().Concat(_taken), 0);
        var stands = new Nearby(_layout.Pieces.SelectMany(p => p.Solids()), 0);
        var houses = new Nearby(_layout.Pieces.Where(p => Catalog.IsBuilding(p.Name)).SelectMany(p => p.Solids()), 0);
        var rows = new Nearby(_layout.Pieces.Where(p => Catalog.IsBuilding(p.Name) || Catalog.Kind(p.Name) == "edge").SelectMany(p => p.Solids()), 0);      // houses, and the walls of gardens
        foreach (var (s, r, side, a, b, area) in _short)
        {
            var dice = Roll(s.Title);
            string[] edges = HomeMixes.GetValueOrDefault(area.Homes)?.Edges.Where(e => e != "").ToArray() is { Length: > 0 } own ? own : r.Class == "old" ? ["plaster"] : ["wall", "fence", "hedge"];
            string edge = "edge_" + dice.Of("edge", edges);
            // a long one is not always the same: a bench and pots before a wall that stands back, or flowers behind it
            string what = b - a < Varied ? "" : dice.Of("what", "", "", "bench", "garden");
            double line = r.Front + (edge == "edge_hedge" ? .7 : .25) + (what == "bench" ? 1.3 : 0);
            Plot Land(double u0, double u1, double v0, double v1) => Ground(r, side, (u0 + u1) / 2, u0, u1, r.Front + v0, r.Front + v1);
            bool Free(Plot land) => Untouched(taken, land, 0) && !UnderDeck(land, .6);
            void Take(Plot land) { _taken.Add(land); taken.Add(land); }
            var mine = new List<Plot>();                                           // the pieces of a wall lie over each other a little
            bool Stand(string name, double u, double off, params string[] paint)
            {
                Put(s, r, side, u, off, name, 0, 0, 0, 0, paint);
                var solids = s.Pieces[^1].Solids().ToArray();
                if (Array.Exists(solids, q => stands.Over(q.Around).Exists(o => o.Overlaps(q))))
                {
                    s.Pieces.RemoveAt(s.Pieces.Count - 1);
                    return false;
                }
                mine.AddRange(solids);
                return true;
            }

            // one machine, in the wall beside a house, where people walk past it on a sidewalk
            double machine = double.NaN;
            bool House(double u0, double u1) => Land(u0, u1, .3, 3) is var beside && houses.Over(beside.Around).Exists(h => h.Overlaps(beside));
            if (r.Walk >= 2 && b - a >= MachineRoom && dice.Chance("machine", .5))
                foreach (double u in new[] { a + .8, b - .8 })
                    if (House(u < (a + b) / 2 ? a - 1.5 : b + .2, u < (a + b) / 2 ? a - .2 : b + 1.5) && Free(Land(u - .6, u + .6, .05, 1.1)) && Stand(dice.Chance("kind", .5) ? "vending_red" : "vending_blue", u, r.Front + .3))
                    {
                        machine = u;
                        Take(Land(u - .6, u + .6, .05, 1.1));
                        break;
                    }

            // the wall, a meter at a time, and cut where something is. Along a narrow lane EdgeLanes sets it at the asphalt, and leaves the mouths open
            double step = r.Course == null ? 1 : .85;
            bool Mouth(double u) => _crossings[r].Exists(c => c.Other.Class == "narrow" && Math.Abs(u - c.U) < c.Edge + 2);
            bool Wall(double u) => u >= a + .5 - Eps && u <= b - .5 + Eps && !(Math.Abs(u - machine) < 1.1) && !Mouth(u) && Free(Land(u - .45, u + .45, line - r.Front - .15, line - r.Front + .15));
            // only in a row of houses and garden walls, or before a house: a piece of wall alone at the corner of a field closes nothing
            bool row = Land(a - 4, b + 4, 0, 8) is var around && rows.Over(around.Around).Exists(h => h.Overlaps(around));
            if (what == "bench" && row && r.Class != "narrow" && Free(Land((a + b) / 2 - 2.4, (a + b) / 2 + 2.4, .1, .9)))
            {
                Stand("shopbench", (a + b) / 2, r.Front + .5);
                foreach (int k in new[] { -1, 1 }) Stand("planter", (a + b) / 2 + k * 1.7, r.Front + .5);
                Take(Land((a + b) / 2 - 2.4, (a + b) / 2 + 2.4, .1, .9));
            }
            for (double u = a + .5; u <= b - .5 + Eps && row && r.Class != "narrow"; u += .1)
            {
                if (!Wall(u)) continue;
                double from = u;
                while (Wall(u + .1)) u += .1;
                int n = 1 + (int)Math.Ceiling((u - from) / step - .02);          // as Edging: they lie over each other a little and end where the stretch does
                for (int i = 0; i < n; i++) Stand(edge, n == 1 ? (from + u) / 2 : from + (u - from) * i / (n - 1), line);
                Take(Land(from - .5, u + .5, 0, line - r.Front + .3));
            }

            double middle = (a + b) / 2, deep = line - r.Front + 1.9;
            if (what == "garden" && row)
                for (int i = 0; i < 4; i++)
                    if (a + 1 + (b - a - 2) * dice.Unit($"x {i}") is var u && Land(u - .5, u + .5, deep - 1.2, deep + 1.5) is var bed && Free(bed))
                        Put(s, r, side, u, r.Front + deep - .7 + 1.7 * dice.Unit($"y {i}"), dice.Of($"plant {i}", "shrub", "flowers_white_yellow", "flowers_pink_white", "shrub"));
            if (b - a >= TreeRoom && Free(Land(middle - 1, middle + 1, deep - 1, deep + 1)) && Stand($"tree_{dice.Of("seed", 1, 2)}_7", middle, r.Front + deep, dice.Chance("cherry", .3) ? "blossom" : "leaf"))
                Take(Land(middle - 1, middle + 1, deep - 1, deep + 1));
            foreach (var q in mine) stands.Add(q);
        }
    }
}
