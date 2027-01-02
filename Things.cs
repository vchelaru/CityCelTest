using System.Globalization;
using System.Numerics;
using CarPhysics;

namespace CityCelTest;

/// <summary>The kinds of things that can be pushed around, and where they stand in the playground. No graphics: a kind has the name of its model.</summary>
public static class Things
{
    /// <summary>Half the width, tail and nose of a parked car, as kit.car in art/ draws it, with its cabin.</summary>
    static readonly Vector2[] CarSide = [new(-1.5f, .24f), new(1.45f, .24f), new(1.5f, .45f), new(1.46f, .7f), new(.4f, 1.5f), new(-1.38f, 1.5f), new(-1.52f, .6f)];

    static readonly Solid Machine = Solid.Between([new(-.525f, 0, 0), new(.525f, 0, 0), new(.525f, .72f, 0), new(-.525f, .72f, 0)], [new(-.525f, 0, 1.88f), new(.525f, 0, 1.88f), new(.525f, .72f, 1.88f), new(-.525f, .72f, 1.88f)], new(0, .36f, .9f));

    public static readonly IReadOnlyDictionary<string, MovableKind> Kinds = new MovableKind[]
    {
        new("crate", 14, Solid.Box(.7f, .7f, .7f)) { Grip = .5f, Bounce = .25f, Lift = .35f },
        new("carton", 4, Solid.Box(.6f, .45f, .4f)) { Grip = .45f, Bounce = .2f, Lift = .5f, Drag = .4f },
        new("cone", 3, Solid.Tapered(.38f, .07f, .7f, new(0, 0, .15f))) { Grip = .5f, Bounce = .35f, Lift = .3f, Drag = .3f },
        new("barrel", 22, Solid.Barrel(.29f, .88f)) { Grip = .45f, Bounce = .3f, Lift = .3f },
        // heavier below than above, but high and thin: a push tips it over, and a hard one turns it in the air
        new("vending_red", 200, Machine) { Grip = 1, Bounce = .25f, Lift = .5f, Breaks = true },
        new("vending_blue", 200, Machine) { Grip = 1, Bounce = .25f, Lift = .5f, Breaks = true },
        // what stands loose before old houses, see Loose in CityGen/Catalog.cs. The box is full of earth, and the bush gives way around its middle
        new("planter", 80, Solid.Profile([new(-.65f, 0), new(.65f, 0), new(.65f, .6f), new(.3f, 1.2f), new(-.3f, 1.2f), new(-.65f, .6f)], .4f, new(0, 0, .36f))) { Grip = .6f, Bounce = .15f, Lift = .4f, Stands = true },
        new("shopbench", 18, Solid.Box(1.4f, .4f, .4f, new(0, 0, .27f))) { Grip = .5f, Bounce = .25f, Lift = .4f, Stands = true },
        // as large as those in the window of a machine, and empty: the wind takes them long before anything else
        new(Can, .1f, Solid.Barrel(.046f, .17f, 8)) { Grip = .3f, Bounce = .4f, Lift = .4f, Drag = .3f, Slight = true },
        // what fell off a car. Its size is that of what fell off, and at most this
        new(Part, 3, Solid.Box(.7f, 1.8f, .4f)) { Grip = .5f, Bounce = .3f, Lift = .3f, Drag = .2f },
        // as heavy as the car that is driven. Its brakes are half on: a push from behind rolls it, and one from the side slides it
        new("car", 700, Solid.Profile(CarSide, 1.46f, new(.1f, 0, .48f), new(.4f, 1.1f, 1.2f)))
        {
            Grip = .4f, Bounce = .15f, Drag = .02f, GripAlong = .25f, GripAcross = .75f, Spring = 1.5f, WheelRadius = Traffic.CarKind.WheelRadius,
            Wheels = [new(.98f, .62f, 0), new(.98f, -.62f, 0), new(-.95f, .62f, 0), new(-.95f, -.62f, 0)],
        },
    }.Concat(CityGen.Catalog.Nobori.Select(Nobori)).Concat(Traffic.CarKind.All.Select(k => k.Body)).Concat([Parked("taxi", "taxibody"), Parked("truck", "truckbody"), Traffic.TrainBodies.Car, Traffic.TrainBodies.Barrier]).ToDictionary(k => k.Name);

    /// <summary>The flag of a shop on its pole. Its foot is most of its weight, so it stands in the wind of an ordinary day, and a car knocks it over and pushes it along.</summary>
    static MovableKind Nobori(string shop) => new("nobori_" + shop, 22, Solid.Box(.5f, .3f, 2.1f, new(-.1f, 0, .3f))) { Grip = .8f, Bounce = .2f, Lift = .4f, Stands = true };

    /// <summary>The same car as one of the traffic, with its wheels in the model.</summary>
    static MovableKind Parked(string name, string body) => Array.Find(Traffic.CarKind.All, k => k.Model == body)!.Body with { Name = name };

    /// <summary>The model of a kind while it moves: of a parked car the body alone, which leans over its wheels.</summary>
    public static string Model(string kind) => kind is "car" or "taxi" or "truck" ? kind + "body" : kind;

    public const string Part = "part";

    /// <summary>What lies out of the world until parts fall off cars. When more fall off than there are of these, the oldest one goes.</summary>
    public static IEnumerable<Placed> Parts => Enumerable.Repeat(new Placed(Part, default, Movables.Nowhere, 0), 48);

    public const string Can = "can";

    static readonly string[] CanColors = ["red", "blue", "yellow", "green", "orange", "pink"];

    /// <summary>The same for the cans of vending machines.</summary>
    public static IEnumerable<Placed> Cans => Enumerable.Range(0, 72).Select(i => new Placed(Can, default, Movables.Nowhere, 0, CanColors[i * 5 % 6]));

    /// <summary>What a vending machine looks like after hits, from the first dent on.</summary>
    public static readonly string[] Wrecks = ["vending_dented", "vending_battered", "vending_wrecked"];

    /// <summary>For the recording.</summary>
    public static string ToText(in Movables.Thrown t) => string.Create(CultureInfo.InvariantCulture,
        $"part body={t.Body} size={t.Size.X},{t.Size.Y},{t.Size.Z} mass={t.Mass} origin={t.Origin.X},{t.Origin.Y} at={t.At.X},{t.At.Y},{t.At.Z} turn={t.Turn.X},{t.Turn.Y},{t.Turn.Z},{t.Turn.W} velocity={t.Velocity.X},{t.Velocity.Y},{t.Velocity.Z} spin={t.Spin.X},{t.Spin.Y},{t.Spin.Z}");

    public static Movables.Thrown Thrown(Func<string, string?> value)
    {
        float[] N(string name) => Array.ConvertAll(value(name)!.Split(','), w => float.Parse(w, CultureInfo.InvariantCulture));
        Vector3 V(string name) => N(name) is var n ? new(n[0], n[1], n[2]) : default;
        float[] o = N("origin"), q = N("turn");
        return new((int)N("body")[0], V("size"), N("mass")[0], new(o[0], o[1]), V("at"), new(q[0], q[1], q[2], q[3]), V("velocity"), V("spin"));
    }

    /// <summary>In the playground, counted from its own 0,0, clear of the ways to its ramps.</summary>
    public static IEnumerable<Placed> InPlayground()
    {
        var all = new List<Placed>();
        // ---- at the start: boxes to the right of the first lane, and parked cars to its left
        Pyramid("crate", new(-40, -8), 4, .7f);
        Pyramid("carton", new(-47, 7.5f), 3, .4f);
        Car(-36, 7, 0, "white");
        Car(-31.5f, 7.2f, 4, "blue");
        Car(-25, 8, 90, "yellow");

        // cones in a triangle, that points at the start, and barrels
        for (int row = 0; row < 4; row++)
            for (int i = 0; i <= row; i++) all.Add(new("cone", new(-50 + row * .9f, -6.5f + (i - row / 2f) * .9f), 0, 0));
        for (int i = 0; i < 5; i++) all.Add(new("barrel", new(-16, 5.4f + i * .62f), 0, i, i % 2 == 0 ? "blue" : "yellow"));
        for (int i = 0; i < 4; i++) all.Add(new("barrel", new(-16, 5.71f + i * .62f), .88f, i, i % 2 == 0 ? "vermilion" : "blue"));

        // ---- on the first of the decks in the north, near its open edge
        const float deck = 3.4f;
        for (int i = 0; i < 8; i++) all.Add(new("barrel", new(-28 + i * 1.3f, 119.5f), deck, i, i % 2 == 0 ? "blue" : "vermilion"));
        for (int row = 0; row < 2; row++)
            for (int i = 0; i < 4; i++) all.Add(new("crate", new(-1.2f, 130 + i * .72f), deck + row * .7f, 0));

        // ---- at the south field: a wall of crates, boxes and more cars
        for (int row = 0; row < 3; row++)
            for (int i = 0; i < 6; i++) all.Add(new("crate", new(0, -82 + (i - 2.5f) * .72f), row * .7f, 0));
        Pyramid("carton", new(6, -88), 4, .4f);
        for (int i = 0; i < 9; i++) all.Add(new("cone", new(-48 + i * 9, -97), 0, 0));                    // a slalom
        Car(14, -80, 180, "teal");
        Car(20, -84, 70, "pink");
        Car(-58, -88, 90, "white");
        Car(-55.5f, -88, 90, "yellow");

        // ---- in the bowl of the derby, from its middle: light things only, in piles between the pillars. None where the derby puts a car: along the oval on which a round begins,
        // and down the middle from north to south, where they stand afterwards
        var derby = Playground.Derby;
        Vector2[] crates = [new(-30, -4), new(10, 20), new(-9, -24), new(30, -14), new(-12, 44), new(6, -10)],
            cartons = [new(28, 12), new(-26, 16), new(10, -20), new(-18, -40), new(-30, -18), new(25, 22), new(-6, -52), new(32, -20)],
            walls = [new(12, 38), new(-12, -38), new(-14, -6), new(16, -45)],
            pins = [new(10, 0), new(-9, 19), new(18, -34), new(-20, 38), new(-12, -16), new(12, 12)];
        for (int i = 0; i < crates.Length; i++) Pyramid("crate", derby + crates[i], 4 + i % 2, .7f);
        foreach (var at in cartons) Pyramid("carton", derby + at, 4, .4f);
        foreach (var at in walls)
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < 8; i++) all.Add(new("crate", derby + at + new Vector2((i - 3.5f) * .72f, 0), row * .7f, 0));
        // barrels as ten pins, the first one toward the way in
        string[] colors = ["blue", "yellow", "vermilion"];
        foreach (var at in pins)
            for (int row = 0; row < 4; row++)
                for (int i = 0; i <= row; i++) all.Add(new("barrel", derby + at + new Vector2(-row * .75f, (i - row / 2f) * .75f), 0, row + i, colors[(row + i) % 3]));
        for (int i = 0; i < 32; i++) all.Add(new("cone", Playground.OnDerby((i + .5f) * MathF.Tau / 32, .9f), 0, 0));
        // and single ones all over the floor, where no pile, no pillar and not the way in is
        var taken = crates.Concat(cartons).Concat(walls).Concat(pins).Concat(Playground.DerbyPillars).ToArray();
        var bowl = new Online.Derby(default, Playground.DerbyWide, Playground.DerbyLong);
        var places = Enumerable.Range(2, Playground.DerbyCars - 1).SelectMany(of => Enumerable.Range(0, of).SelectMany(slot => new[] { bowl.Begins(slot, of).At, bowl.After(slot, of).At })).Distinct().ToArray();
        var singles = new List<Vector2>();
        var moved = new List<int>();
        bool OnPlace(Vector2 at) => places.Any(p => Vector2.Distance(p, at) < Playground.DerbyClear + .5f);
        bool Free(Vector2 at) => OnFloor(at) && !taken.Any(t => Vector2.Distance(t, at) < 6) && !OnPlace(at) && !singles.Any(o => Vector2.Distance(o, at) < 3);
        static bool OnFloor(Vector2 at) => at.X * at.X / (Playground.DerbyWide * Playground.DerbyWide) + at.Y * at.Y / (Playground.DerbyLong * Playground.DerbyLong) <= .7f && !(at.X > 20 && MathF.Abs(at.Y) < 6);
        for (int x = -36, n = 0; x <= 36; x += 6)
            for (int y = -54; y <= 54; y += 6, n++)
            {
                var at = new Vector2(x + n * 7 % 5 - 2, y + n * 11 % 5 - 2);
                if (!OnFloor(at)) continue;
                if (taken.Any(t => Vector2.Distance(t, at) < 6)) continue;
                if (OnPlace(at)) moved.Add(all.Count);
                else singles.Add(at);
                all.Add(n % 3 == 0 ? new("crate", derby + at, 0, n) : n % 3 == 1 ? new("carton", derby + at, 0, n) : new("barrel", derby + at, 0, n, colors[n % 3]));
            }
        // one that would stand on a place stands beside it, as near as there is room between the others
        foreach (int i in moved)
        {
            var at = all[i].Position - derby;
            for (int far = 1, found = 0; found == 0; far++)
                for (int turn = 0; turn < 8 && found == 0; turn++)
                    if (Free(at + Step(far, turn))) (at, found) = (at + Step(far, turn), 1);
            singles.Add(at);
            all[i] = all[i] with { Position = derby + at };
        }
        return all;

        static Vector2 Step(int far, int turn) => new Vector2(MathF.Cos(turn * MathF.Tau / 8), MathF.Sin(turn * MathF.Tau / 8)) * far;

        void Car(float x, float y, float degrees, string color) => all.Add(new("car", new(x, y), 0, degrees * MathF.PI / 180, color));

        // side by side across the way of a car that comes from the west, one less in every row
        void Pyramid(string kind, Vector2 at, int wide, float high)
        {
            float apart = Kinds[kind].Solid.Wide * 2 + .03f;
            for (int row = 0; row < wide; row++)
                for (int i = 0; i < wide - row; i++) all.Add(new(kind, at + new Vector2(0, (i - (wide - row - 1) / 2f) * apart), row * high, 0));
        }
    }

    /// <summary>In the city.</summary>
    public static Placed[] InCity(Vector2 playground, float rise = 0) => InPlayground().Select(p => p with { Position = p.Position + playground, Height = p.Height + rise }).ToArray();

    /// <summary>All that can be pushed in the game, and what stops the car on rails. traffic: null without any. rails: some town has a railway.</summary>
    public static Placed[] InGame(Vector2 playground, float rise, Traffic.TrafficSettings? traffic, bool rails = false) =>
        InCity(playground, rise).Concat(Parts).Concat(Cans).Concat(rails ? Traffic.TrainBodies.Bodies : []).Concat(traffic == null ? [] : Traffic.Cars.Bodies(traffic)).ToArray();

    /// <summary>For the recording: a line for each, with its kind, x, y, height, heading and color.</summary>
    public static string ToText(IEnumerable<Placed> all) =>
        string.Join('\n', all.Select(p => string.Create(CultureInfo.InvariantCulture, $"{p.Kind} {p.Position.X} {p.Position.Y} {p.Height} {p.Heading} {p.Color}")));

    public static Movables Parse(string text) => new(text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split(' ')).Select(w =>
    {
        float Number(int i) => float.Parse(w[i], CultureInfo.InvariantCulture);
        return new Placed(w[0], new(Number(1), Number(2)), Number(3), Number(4), w[5]);
    }), Kinds);
}
