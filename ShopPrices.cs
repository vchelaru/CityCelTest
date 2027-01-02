using System.Globalization;

namespace CityCelTest;

/// <summary>The player's money, in all shops and for all jobs, never below 0. file: where it is kept until the next time, see KeptSettings, and mode: what its lines there begin with. money: what a player has who never had any, paint.txt.</summary>
public sealed class Purse(long money, string? file = null, string mode = "")
{
    public long Money { get; private set; } = long.TryParse(KeptSettings.Read(file, mode + "money"), NumberStyles.None, CultureInfo.InvariantCulture, out long kept) ? kept : money;

    public void Earn(long yen) => Set(Money + yen);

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
        Set(Money - costs);
        return true;
    }
}

/// <summary>shops.txt: what gas costs for a liter, a repair for each percent of damage, by the file of the car, and each of the mods, by its name there.</summary>
public sealed record ShopPrices(int Gas, Dictionary<string, int> Repairs, Dictionary<string, int> Mods)
{
    /// <summary>Throws a FormatException that names the line.</summary>
    public static ShopPrices Parse(string text)
    {
        int? gas = null;
        var repairs = new Dictionary<string, int>();
        var mods = new Dictionary<string, int>();
        int number = 0;
        foreach (var raw in text.Split('\n'))
        {
            number++;
            var words = raw.Split('#')[0].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) continue;
            int Yen(string word) => int.TryParse(word, NumberStyles.None, CultureInfo.InvariantCulture, out int yen) && yen > 0 ? yen : throw new FormatException($"shops.txt, line {number}: a price is a whole number of yen above 0, not '{word}'");
            if (words is ["gas", var liter]) gas = Yen(liter);
            else if (words is ["repair", var car, var percent]) repairs[$"cars/{car}.txt"] = Yen(percent);
            else if (words is ["mod", var mod, var price]) mods[CityCelTest.Mods.All.Any(m => m.Id == mod) ? mod : throw new FormatException($"shops.txt, line {number}: there is no mod '{mod}'")] = Yen(price);
            else throw new FormatException($"shops.txt, line {number}: write gas <yen>, repair <car> <yen>, or mod <name> <yen>");
        }
        if (gas == null) throw new FormatException("shops.txt has no price of gas");
        foreach (var (id, _, _) in CityCelTest.Mods.All) if (!mods.ContainsKey(id)) throw new FormatException($"shops.txt has no price of the mod {id}");
        return new(gas.Value, repairs, mods);
    }

    /// <summary>For all of the damage, in whole percent. 0 for a car without a price, which can't be repaired there.</summary>
    public long Repair(string car, int damage) => (long)Repairs.GetValueOrDefault(car) * damage;

    /// <summary>The same when somebody else may pay for it (free). Free: they do, so it is a repair that costs nothing, and not a whole car or one without a price.</summary>
    public (long Costs, bool Free) Repair(string car, int damage, bool free) => free && damage > 0 ? (0, true) : (Repair(car, damage), false);

    /// <summary>As much as is missing, or as the money buys. Without any money all that is missing, so that the shop shows its price, which Purse.Pay then refuses.</summary>
    public (double Liters, long Costs) Fill(double missing, long money)
    {
        long costs = (long)Math.Ceiling(missing * Gas);
        return costs <= money || money <= 0 ? (missing, costs) : ((double)money / Gas, money);
    }
}
