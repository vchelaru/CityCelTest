using System.Globalization;

namespace CityCelTest;

/// <summary>The player's money, in all shops and for all jobs, never below 0. file: where it is kept until the next time, see KeptSettings, and mode: what its lines there begin with. money: what a player has who never had any, paint.txt.</summary>
public sealed class Purse(long money, string? file = null, string mode = "")
{
    public long Money { get; private set; } = long.TryParse(KeptSettings.Read(file, mode + "money"), NumberStyles.None, CultureInfo.InvariantCulture, out long kept) ? kept : money;

    /// <summary>Hears of every gain, and of every cost as a number below 0, so that the money on the screen shows it. Not of what a state sets.</summary>
    public Action<long>? Moved { get; set; }

    public void Earn(long yen) => Move(Money + yen);

    void Move(long to)
    {
        long was = Money;
        Set(to);
        if (Money != was) Moved?.Invoke(Money - was);
    }

    /// <summary>For a state of states.txt: so much is in it.</summary>
    internal void Be(long yen) => Set(yen);

    void Set(long yen)
    {
        if (yen == Money) return;
        Money = Math.Max(yen, 0);
        KeptSettings.Write(file, mode + "money", Money.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>False: there is too little, and nothing is paid.</summary>
    public bool Pay(long costs)
    {
        if (costs > Money) return false;
        Move(Money - costs);
        return true;
    }
}

/// <summary>
/// What the player has bought at each shop of one kind, by the name of its spot: "gas" in liters at the gas stations, "repair" in percent of damage at the repair shops.
/// It is kept as the money is that paid for it: file, see KeptSettings, in a line of its own for each kind.
/// </summary>
public sealed class Bought(string what, string? file = null, string mode = "")
{
    readonly Dictionary<string, double> _much = CarsKept.Pairs(file, mode + what).Select(p => (p.Car, Much: double.TryParse(p.What, NumberStyles.Float, CultureInfo.InvariantCulture, out double m) ? m : 0))
        .GroupBy(p => p.Car).ToDictionary(g => g.Key, g => g.First().Much);

    public double At(string shop) => _much.GetValueOrDefault(shop);

    public void Buy(string shop, double much)
    {
        _much[shop] = At(shop) + much;
        CarsKept.Write(file, mode + what, _much.Select(m => (m.Key, m.Value.ToString("R", CultureInfo.InvariantCulture))));
    }
}

/// <summary>
/// shops.txt: what gas costs for a liter, how many liters count as a tank at every gas station, a repair for each percent of damage, by the file of the car, and each of the mods, by its name there. And what the prices are counted in: what a delivery of a minute pays, and how much more a longer one does.
/// Gas and repairs cost a player less at a shop the more they bought there: Share.
/// </summary>
public sealed record ShopPrices(int Gas, double Tank, Dictionary<string, int> Repairs, Dictionary<string, int> Mods, Stories.MinutePay Delivery)
{
    /// <summary>Throws a FormatException that names the line.</summary>
    public static ShopPrices Parse(string text)
    {
        int? gas = null;
        double? tank = null;
        var repairs = new Dictionary<string, int>();
        var mods = new Dictionary<string, int>();
        Stories.MinutePay? delivery = null;
        int number = 0;
        foreach (var raw in text.Split('\n'))
        {
            number++;
            var words = raw.Split('#')[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) continue;
            int Yen(string word) => int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out int yen) && yen > 0 ? yen : throw new FormatException($"shops.txt, line {number}: a price is a whole number of yen above 0, not '{word}'");
            if (words is ["gas", var liter]) gas = Yen(liter);
            else if (words is ["tank", var liters]) tank = double.TryParse(liters, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double l) && l > 0 ? l : throw new FormatException($"shops.txt, line {number}: a tank is a number of liters above 0, not '{liters}'");
            else if (words is ["delivery", var minute, var more]) delivery = new(Yen(minute), int.TryParse(more, NumberStyles.None, CultureInfo.InvariantCulture, out int percent) ? percent : throw new FormatException($"shops.txt, line {number}: what a further minute adds is a whole number of percent, not '{more}'"));
            else if (words is ["repair", var car, var percent]) repairs[$"cars/{car}.txt"] = Yen(percent);
            else if (words is ["mod", var mod, var price]) mods[CityCelTest.Mods.All.Any(m => m.Id == mod) ? mod : throw new FormatException($"shops.txt, line {number}: there is no mod '{mod}'")] = Yen(price);
            else throw new FormatException($"shops.txt, line {number}: write gas <yen>, tank <liters>, delivery <yen> <percent>, repair <car> <yen>, or mod <name> <yen>");
        }
        if (gas == null) throw new FormatException("shops.txt has no price of gas");
        if (tank == null) throw new FormatException("shops.txt has no liters of a tank");
        foreach (var (id, _, _) in CityCelTest.Mods.All) if (!mods.ContainsKey(id)) throw new FormatException($"shops.txt has no price of the mod {id}");
        if (delivery == null) throw new FormatException("shops.txt has no pay of a delivery");
        return new(gas.Value, tank.Value, repairs, mods, delivery.Value);
    }

    /// <summary>
    /// How much of a price is left at a shop where the player has bought so much: 3 % less for each of the first 5, and 1 % less for each one after those. A part counts as that part.
    /// One is a tank at a gas station and a full repair, 100 percent of damage, at a repair shop.
    /// </summary>
    static double Share(double times) => Math.Pow(.97, Math.Min(times, 5)) * Math.Pow(.99, Math.Max(times - 5, 0));

    static long At(int usual, double times) => (long)Math.Round(usual * Share(times));

    static int Off(double times) => (int)Math.Round(100 * (1 - Share(times)));

    /// <summary>For a percent of damage of this car, in whole yen, at a shop that has repaired so many percent for the player. 0 for a car without a price, which can't be repaired there.</summary>
    public long RepairAt(string car, double repaired) => At(Repairs.GetValueOrDefault(car), repaired / 100);

    /// <summary>How much less than the price of shops.txt that is, in whole percent.</summary>
    public int RepairOff(double repaired) => Off(repaired / 100);

    /// <summary>For all of the damage, in whole percent. All of the repair costs what a percent does at its start.</summary>
    public long Repair(string car, int damage, double repaired) => RepairAt(car, repaired) * damage;

    /// <summary>The same when somebody else may pay for it (free). Free: they do, so it is a repair that costs nothing, and not a whole car or one without a price.</summary>
    public (long Costs, bool Free) Repair(string car, int damage, double repaired, bool free) => free && damage > 0 ? (0, true) : (Repair(car, damage, repaired), false);

    /// <summary>For a liter, in whole yen, at a station where the player has bought so many liters.</summary>
    public long GasAt(double bought) => At(Gas, bought / Tank);

    /// <summary>How much less than the price of shops.txt that is, in whole percent.</summary>
    public int GasOff(double bought) => Off(bought / Tank);

    /// <summary>
    /// As much as is missing, or as the money buys. Without any money all that is missing, so that the shop shows its price, which Purse.Pay then refuses.
    /// bought: at this station before, in liters. All of the fill costs what a liter does at its start.
    /// </summary>
    public (double Liters, long Costs) Fill(double missing, long money, double bought)
    {
        long liter = GasAt(bought), costs = (long)Math.Ceiling(missing * liter);
        return costs <= money || money <= 0 ? (missing, costs) : ((double)money / liter, money);
    }
}
