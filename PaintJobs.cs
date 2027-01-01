using System.Globalization;

namespace CityCelTest;

/// <summary>A look that the paint shop sells: a material for the body and one for the roof.</summary>
public sealed record PaintLook(string Name, string Body, string Roof, int Price);

/// <summary>paint.txt: what a player begins with, from how much damage on in percent no car is painted, the looks, and the cars that can be painted, each with the name of the look it comes with.</summary>
public sealed record PaintPlan(long Money, int Limit, PaintLook[] Looks, Dictionary<string, string> Cars)
{
    /// <summary>What a player begins with in Story Mode.</summary>
    public long StoryMoney { get; init; }
    const int Most = 5, Longest = 14;                                    // that fit beside the first look, and into a card

    /// <summary>The one with this name, which another player may have said: anything can be in it. Null: there is none here.</summary>
    public PaintLook? Named(string? name)
    {
        foreach (var l in Looks) if (l.Name == name) return l;
        return null;
    }

    /// <summary>colors: the materials that a copy of a model can have. Throws a FormatException that names the line.</summary>
    public static PaintPlan Parse(string text, IReadOnlySet<string> colors)
    {
        long? money = null;
        long story = 0;
        int? limit = null;
        var looks = new List<PaintLook>();
        var cars = new Dictionary<string, string>();
        int number = 0;
        foreach (var raw in text.Split('\n'))
        {
            number++;
            var line = raw.Split('#')[0].Trim();
            if (line == "") continue;
            FormatException Wrong(string what) => new($"paint.txt, line {number}: {what}");
            string Name(string name) => name.Length is > 0 and <= Longest ? name : throw Wrong($"a look has a name of 1 to {Longest} letters, not '{name}'");
            var (first, rest) = line.Split(' ', 2) is [var a, var b] ? (a, b.Trim()) : (line, "");
            var (before, after) = rest.Split(':', 2, StringSplitOptions.TrimEntries) is [var c, var d] ? (c, d) : (rest, "");
            long Yen() => long.TryParse(rest, NumberStyles.None, CultureInfo.InvariantCulture, out long m) ? m : throw Wrong($"{first} is a whole number of yen, not '{rest}'");
            if (first == "money") money = Yen();
            else if (first == "story_money") story = Yen();
            else if (first == "limit") limit = int.TryParse(rest, NumberStyles.None, CultureInfo.InvariantCulture, out int l) && l is >= 1 and <= 101 ? l : throw Wrong($"limit is a whole number from 1 to 101, not '{rest}'");
            else if (first == "look")
            {
                if (after.Split(' ', StringSplitOptions.RemoveEmptyEntries) is not [var body, var roof, var yen] || !int.TryParse(yen, NumberStyles.None, CultureInfo.InvariantCulture, out int price)) throw Wrong("write look <name>: <body> <roof> <yen>");
                foreach (var color in new[] { body, roof }) if (!colors.Contains(color)) throw Wrong($"'{color}' is not among the first {colors.Count} materials of materials.txt");
                if (looks.Exists(l => l.Name == before)) throw Wrong($"there is another look {before}");
                if (looks.Count == Most) throw Wrong($"only {Most} looks fit on the screen");
                looks.Add(new(Name(before), body, roof, price));
            }
            else if (first == "car") cars[$"cars/{before}.txt"] = Name(after);
            else throw Wrong($"'{first}' is unknown here: use money, story_money, limit, look or car");
        }
        return new(money ?? throw new FormatException("paint.txt has no money"), limit ?? throw new FormatException("paint.txt has no limit"), looks.ToArray(), cars) { StoryMoney = story };
    }
}

/// <summary>The looks that the player has bought: each for one car. Null is the look that a car comes with. They are kept as the money is that paid for them: file, see KeptSettings, and looks, those that there are.</summary>
public sealed class PaintJobs(Purse purse, string? file = null, IEnumerable<PaintLook>? looks = null, string mode = "")
{
    readonly HashSet<(string Car, string Look)> _bought = [.. CarsKept.Pairs(file, mode + "looks")];
    readonly Dictionary<string, PaintLook?> _on = CarsKept.Pairs(file, mode + "wears").Select(w => (w.Car, Look: looks?.FirstOrDefault(l => l.Name == w.What))).Where(w => w.Look != null).ToDictionary(w => w.Car, w => w.Look);

    public PaintLook? On(string car) => _on.GetValueOrDefault(car);
    public bool Owns(string car, PaintLook? look) => look == null || _bought.Contains((car, look.Name));
    /// <summary>What it costs now: nothing when it is theirs.</summary>
    public int Costs(string car, PaintLook? look) => Owns(car, look) ? 0 : look!.Price;

    /// <summary>A car is painted below this much damage, in percent.</summary>
    public static bool Refuses(PaintPlan plan, int damage) => damage >= plan.Limit;

    /// <summary>Paints the car, and pays for it the first time. False: there is too little money, and nothing has changed.</summary>
    public bool Paint(string car, PaintLook? look)
    {
        if (!purse.Pay(Costs(car, look))) return false;
        if (look != null) _bought.Add((car, look.Name));
        _on[car] = look;
        CarsKept.Write(file, mode + "looks", _bought);
        CarsKept.Write(file, mode + "wears", _on.Where(o => o.Value != null).Select(o => (o.Key, o.Value!.Name)));
        return true;
    }
}
