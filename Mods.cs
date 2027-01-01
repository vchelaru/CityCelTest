namespace CityCelTest;

/// <summary>What the player has bought in the shop for mods, each for one car. It is kept as the money is that paid for it: file, see KeptSettings.</summary>
public sealed class Mods(Purse purse, string? file = null, string mode = "")
{
    /// <summary>By the names that shops.txt has, in the order of the shop, with what it says about them.</summary>
    public static readonly (string Id, string Name, string About)[] All = [(RamBar, "Ram bar", "Ram other cars with your front: no damage. Walls still hurt")];
    public const string RamBar = "ram_bar";

    readonly HashSet<(string Car, string Mod)> _bought = [.. CarsKept.Pairs(file, mode + "mods")];

    public bool Owns(string car, string mod) => _bought.Contains((car, mod));

    /// <summary>False: there is too little money, or the car has it, and nothing has changed.</summary>
    public bool Buy(string car, string mod, int price)
    {
        if (Owns(car, mod) || !purse.Pay(price)) return false;
        _bought.Add((car, mod));
        CarsKept.Write(file, mode + "mods", _bought);
        return true;
    }
}
