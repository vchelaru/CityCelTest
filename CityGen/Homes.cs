namespace CityGen;

/// <summary>
/// What the word homes= of an area does: every home draws its own distance from the street, what stands at the edge of its garden and where the car is.
/// Shares and distances are those of WORLD-LOOK.md under "Build". Two neighbors never get the same.
/// </summary>
public sealed partial class CityBuilder
{
    enum CarPlace { None, Corner, Roof, Garage }

    /// <summary>
    /// Wide, Narrow: of 100 homes with room beside the door, and of 100 narrow ones, how many have each place for a car. The rest has none. Only the narrow one has a model with a garage.
    /// Near, Deep: m from the street without a car before the house. Edges: what comes up how often.
    /// </summary>
    sealed record HomeMix((CarPlace Place, int Of100)[] Wide, (CarPlace Place, int Of100)[] Narrow, double Near, double Deep, string[] Edges)
    {
        /// <summary>Of rows of any old buildings instead of homes: of 100 lots, how many are left open, and with what. See PlaceBetween.</summary>
        public (string What, int Of100)[]? Between { get; init; }
        /// <summary>m: the widest lot that is left open.</summary>
        public double Widest { get; init; } = 9;
        /// <summary>How often the car in such a place is a small truck.</summary>
        public double Trucks { get; init; }
    }

    static readonly Dictionary<string, HomeMix> HomeMixes = new()
    {
        ["suburb"] = new([(CarPlace.Corner, 36), (CarPlace.Roof, 11)], [(CarPlace.Corner, 18), (CarPlace.Garage, 38)], .9, 4.2, ["wall", "wall", "hedge", "hedge", "hedge", "fence", "fence", ""]),
        ["city"] = new([(CarPlace.Corner, 14)], [(CarPlace.Corner, 5), (CarPlace.Garage, 9)], .3, 1.9, ["wall", "wall", "fence", "hedge", "", "", ""]),
        // rows of shops and workshops: only how far each stands back is drawn, and between them now and then a garden behind its wall or a car in a gap
        ["old"] = new([], [], 0, 1.1, []) { Between = [("garden", 7), ("gap", 6)] },
        // the same of craftsmen: less in line, with a car or a small truck in a gap and yards with a shed
        ["craft"] = new([], [], 0, 2.2, []) { Between = [("garden", 3), ("gap", 10), ("yard", 16)], Trucks = .6 },
        // samurai: far back behind walls and hedges, with whole lots of garden between them and no cars. A bukeyashiki has all that in its model
        ["samurai"] = new([], [], 3.2, 4.6, ["plaster", "plaster", "hedge"]) { Between = [("garden", 28)], Widest = 20 },
    };
    /// <summary>What homes= can be.</summary>
    public static IEnumerable<string> HomeKinds => HomeMixes.Keys;

    const double CarDeep = 4.1;                                                   // m that a car needs before a house, standing across the street
    const double CarWide = 2.5;

    /// <summary>Set: m from the street. Edge: the piece at the street, or "". Turned: its side faces the street. Way: the side of the lot with the car or, without one, the back of a turned house. Instead: no building, but this.</summary>
    sealed record Home(double Set, string Edge, CarPlace Car, bool HasCar, bool Turned, int Way, string Instead = "", bool Truck = false);

    /// <summary>How much deeper a lot is for it. type: the building's.</summary>
    static double HomeRoom(string homes, string type)
    {
        if (homes == "" || HomeMixes[homes] is var mix && (mix.Between == null ? Catalog.Kind(type) is not ("house" or "townhouse") : Walled(type))) return 0;
        return Math.Max(mix.Deep, mix.Wide.Length > 0 ? CarDeep : 0);
    }
    /// <summary>Whether the model has its wall and its garden already.</summary>
    static bool Walled(string type) => type == "bukeyashiki";

    /// <summary>The draws of a row, one after the other: a home that would repeat the one before it draws again.</summary>
    void DrawHomes(List<Lot> lots, Measure along, string row, string homes)
    {
        if (homes == "") return;
        var mix = HomeMixes[homes];
        Home? before = null;
        double end = double.MinValue;
        foreach (var lot in lots)
        {
            if (lot.Start - end > 2) before = null;                               // a gap lies between them
            end = lot.Start + lot.Width;
            string kind = Catalog.Kind(lot.Use.Type);
            if (lot.Order != null || mix.Between == null && kind is not ("house" or "townhouse")) { before = null; continue; }
            Home? best = null;
            int least = int.MaxValue;
            for (int go = 0; go < 8 && least > 0; go++)
            {
                var one = Draw(Roll($"home {row}/{Whole(along.U(lot.Start))} {go}"), kind, lot);
                int same = before == null ? 0 : (Math.Abs(one.Set - before.Set) < (homes == "suburb" ? .7 : .3) ? 1 : 0) + (one.Edge != "" && one.Edge == before.Edge ? 1 : 0)
                    + (one.Car != CarPlace.None && one.Car == before.Car ? 2 : 0) + (one.Instead != "" && before.Instead != "" ? 4 : 0);
                if (same < least) (least, best) = (same, one);
            }
            before = lot.Home = best;
            lot.Use = lot.Use with { Depth = lot.Use.Depth - HomeRoom(homes, lot.Use.Type) + best!.Set };
        }

        Home Draw(Dice dice, string kind, Lot lot)
        {
            double set = Math.Round(mix.Near + (mix.Deep - mix.Near) * dice.Unit("set"), 2);
            if (mix.Between is { } between)
            {
                double instead = lot.Corner == 0 && lot.Width > 5.5 && lot.Width < mix.Widest ? 100 * dice.Unit("instead") : 100;
                string open = between.FirstOrDefault(b => (instead -= b.Of100) < 0).What ?? "";
                return new(Walled(kind) ? 0 : set, Walled(kind) || mix.Edges.Length == 0 ? "" : dice.Of("edge", mix.Edges), CarPlace.None, dice.Chance("car", .8), false, dice.Chance("way", .5) ? 1 : -1, open, dice.Chance("truck", mix.Trucks));
            }
            double roll = 100 * dice.Unit("place");
            var car = (kind == "townhouse" ? mix.Narrow : mix.Wide).FirstOrDefault(p => (roll -= p.Of100) < 0).Place;
            if (car is CarPlace.Corner or CarPlace.Roof) set = CarDeep;
            if (car == CarPlace.Garage) set = Math.Min(set, 1.4);                 // the shutter opens to the street
            return new(set, car == CarPlace.Garage ? "" : dice.Of("edge", mix.Edges), car, dice.Chance("car", .7), kind == "house" && lot.Corner == 0 && dice.Chance("turned", .4), dice.Chance("way", .5) ? 1 : -1);
        }
    }

    /// <summary>One home with its garden. P and Pave as in PlaceBuilding, but across the lot from its middle and from the street.</summary>
    void PlaceHome(Lot lot, Home home, Dice dice, string wall, string roof, Action<string, double, double, int, string[]> p, Action<string, double, double, double, double> pave)
    {
        double half = lot.Width / 2, set = home.Set;
        string kind = Catalog.Kind(lot.Use.Type);
        void P(string name, double x, double y, int turn = 0, params string[] paint) => p(name, x, y, turn, paint);
        bool narrow = kind == "townhouse", before = home.Car is CarPlace.Corner or CarPlace.Roof;
        string model = !narrow ? "home" + lot.Use.Type[5..] : home.Car == CarPlace.Garage ? "townhouse" : "rowhome";
        double wide = Catalog.Width(model);
        // the door is on the right of a house, or beside a turned one, so the car stands on the other side
        int way = home.Turned ? home.Way : -1;
        double door = home.Turned ? -way * (half - .8) : narrow ? 1.65 : 2.2, car = way * (half - .2 - CarWide / 2);
        if (home.Turned) P(model, way * (half - .65 - 7), set + wide / 2, way > 0 ? 270 : 90, wall, roof);
        else P(model, 0, set, 0, wall, roof);

        // paved where a car stands, where someone walks and beside the house. The rest of the garden is green
        bool open = home.Edge == "" && !before || set < 1.5;
        if (open) pave("pave_sidewalk", -half, half, -.05, set + .3);
        else
        {
            pave("pave_stone", door - .55, door + .55, -.05, set + .3);
            if (before) pave("pave_concrete", car - CarWide / 2, car + CarWide / 2, -.05, set + .2);
        }
        double body = home.Turned ? 7 : wide;
        double from = home.Turned ? way * (half - .65 - 3.5) - body / 2 : -body / 2;
        pave("pave_sidewalk", -half, from + .2, set - .05, lot.Use.Depth);
        pave("pave_sidewalk", from + body - .2, half, set - .05, lot.Use.Depth);

        if (before)
        {
            if (home.HasCar) P("car", car, 2.05, dice.Chance("backwards", .5) ? 90 : 270, dice.Of("color", "teal", "yellow", "gray", "white", "blue", "green", "pink", "white", "gray"));
            if (home.Car == CarPlace.Roof) P("carport", car, 2.05);
        }
        if (home.Edge != "")
        {
            string edge = $"edge_{home.Edge}";
            var free = new List<(double A, double B)> { (-half + .12, half - .12) };
            void Open(double at, double w) => free = free.SelectMany(f => new[] { (f.A, Math.Min(f.B, at - w / 2)), (Math.Max(f.A, at + w / 2), f.B) }).Where(f => f.Item2 - f.Item1 > .45).ToList();
            Open(door, 1.1);
            if (before) Open(car, CarWide);
            double thick = home.Edge == "hedge" ? .36 : .2;
            foreach (var (a, b) in free) Run(edge, a, b, thick, false);
            // to the neighbor on one side, who does the same on the other. A car stands open to the street: the edge goes to the side without it
            if (set > 1.4) Run(edge, .3, set + 1.6, (before && car < 0 ? 1 : -1) * (half - thick), true);
        }
        if (open) return;
        for (int i = 0; i < 3 + (int)set; i++)
        {
            double x = (dice.Unit($"x {i}") * 2 - 1) * (half - .9), y = .8 + Math.Max(set - 1.5, .1) * dice.Unit($"y {i}");
            if (Math.Abs(x - door) < 1 || before && Math.Abs(x - car) < CarWide / 2 + .5) continue;
            P(dice.Of($"plant {i}", "shrub", "flowers_white_yellow", "flowers_pink_white", "shrub", "tuft"), x, y, dice.Below($"turn {i}", 360));
        }

        // pieces of a meter that lie over each other a little, so that they end where they should
        void Run(string piece, double a, double b, double at, bool across)
        {
            const double one = 1;
            if (b - a < one) { if (piece == "edge_hedge") P("shrub", across ? at : (a + b) / 2, across ? (a + b) / 2 : at + .1); return; }
            int n = (int)Math.Ceiling((b - a) / one - .02);
            for (int i = 0; i < n; i++)
            {
                double u = a + one / 2 + (n == 1 ? 0 : (b - a - one) * i / (n - 1));
                if (across) P(piece, at, u, 90); else P(piece, u, at);
            }
        }
    }

    /// <summary>Where a row of old houses leaves a place open: a garden behind its wall or hedge, a gap with a car, or a yard with a shed.</summary>
    void PlaceBetween(Lot lot, Home home, Dice dice, Action<string, double, double, int, string[]> p, Action<string, double, double, double, double> pave)
    {
        double half = lot.Width / 2;
        void P(string name, double x, double y, int turn = 0, params string[] paint) => p(name, x, y, turn, paint);
        void Wall(double y, double a = -99, double b = 99) => Edging(home.Edge == "" ? "edge_plaster" : "edge_" + home.Edge, Math.Max(a, -half + Clipped(lot, -1)), Math.Min(b, half - Clipped(lot, 1)), y, p);
        if (home.Instead == "garden")
        {
            double at = home.Edge == "hedge" ? .7 : .25;
            if (Lit(lot.Road, lot.Side, lot.At))
            {
                P("lantern", 0, LanternBack);
                Wall(at, b: -.55);
                Wall(at, a: .55);
            }
            else Wall(at);
            P($"tree_{dice.Of("seed", 1, 2)}_7", home.Way * (half - 2.2), 3.4, 0, dice.Chance("cherry", .3) ? "blossom" : "leaf");
            for (int i = 0; i < 4; i++) P(dice.Of($"plant {i}", "shrub", "flowers_white_yellow", "shrub"), (dice.Unit($"x {i}") * 2 - 1) * (half - 1), 1.4 + 4 * dice.Unit($"y {i}"));
            return;
        }
        bool yard = home.Instead == "yard", truck = home.Truck;
        pave(yard ? "pave_sand" : "pave_stone", -half, half, -.05, yard ? 7.4 : 6.4);
        if (yard) P("shed", -home.Way * (half - 2.7), 3.2);
        else Wall(6.2);
        if (yard && !home.HasCar) { P("shrub", home.Way * (half - .9), 5.6); return; }
        if (truck) P("truck", home.Way * (half - 1.7), 3.6, 90);
        else P("car", home.Way * (half - 1.7), 3.6, 90, dice.Of("color", "gray", "white", "teal", "yellow", "white"));
        if (!yard) P("shrub", -home.Way * (half - .8), 5.3);
    }

    /// <summary>What stands before a house that is set back behind a wall or a hedge: that, with a way in at the door, and a few plants.</summary>
    void PlaceFront(Lot lot, Home home, Dice dice, Action<string, double, double, int, string[]> p, Action<string, double, double, double, double> pave)
    {
        double half = lot.Width / 2, door = Catalog.Door(lot.Use.Type), at = home.Edge == "hedge" ? .7 : .25;
        pave("pave_stone", door - .7, door + .7, -.05, home.Set + .5);
        Edging("edge_" + home.Edge, -half + Clipped(lot, -1), door - .8, at, p);
        bool lit = Lit(lot.Road, lot.Side, lot.At);
        if (lit) p("lantern", door + 1.3, LanternBack, 0, []);
        Edging("edge_" + home.Edge, door + (lit ? 1.85 : .8), half - Clipped(lot, 1), at, p);
        if (half > 3) p($"tree_{dice.Of("seed", 1, 2)}_7", -half + 1.6, 1.9, 0, [dice.Chance("cherry", .3) ? "blossom" : "leaf"]);
        for (int i = 0; i < 3; i++)
            if ((dice.Unit($"x {i}") * 2 - 1) * (half - .8) is var x && Math.Abs(x - door) > 1.1) p(dice.Of($"plant {i}", "shrub", "flowers_white_yellow", "shrub"), x, 1.2 + (home.Set - 2) * dice.Unit($"y {i}"), 0, []);
    }

    readonly List<(double X, double Y)> _lanterns = new();
    const double LanternBack = .55;                                               // m from the street to the middle of a stone lantern, which is .84 wide

    /// <summary>Whether a stone lantern belongs there: samurai have no shops and no street lamps, so one stands in the line of the walls about every 25 to 30 m, on either side.</summary>
    bool Lit(Road r, int side, double u)
    {
        var (x, y) = r.At(u, side * (r.Front + 1));
        if (ZoneAt(x, y, r.Section).Homes != "samurai" || _lanterns.Exists(l => Far(l.X, l.Y, x, y) < 24)) return false;
        _lanterns.Add((x, y));
        return true;
    }

    /// <summary>m that a wall ends before the left (-1) or right end of its lot: at the mouth of a narrow lane a car needs them to get around the corner.</summary>
    double Clipped(Lot lot, int end)
    {
        double u = lot.U(end * Along(lot.Road, lot.Side) < 0 ? lot.Start : lot.Start + lot.Width);
        return _crossings[lot.Road].Exists(c => c.Other.Class == "narrow" && Math.Abs(u - c.U) < c.Edge + 1.5) ? 1.3 : 0;
    }

    /// <summary>Pieces of a meter that lie over each other a little, so that they end where they should.</summary>
    static void Edging(string piece, double a, double b, double y, Action<string, double, double, int, string[]> p)
    {
        if (b - a < 1) return;
        int n = (int)Math.Ceiling(b - a - .02);
        for (int i = 0; i < n; i++) p(piece, n == 1 ? (a + b) / 2 : a + .5 + (b - a - 1) * i / (n - 1), y, 0, []);
    }
}
