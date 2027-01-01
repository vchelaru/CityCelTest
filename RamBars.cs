using CarPhysics;
using Online;

namespace CityCelTest;

/// <summary>Who has a ram bar, and what it does: see Online.RamBar for the rule. In an event everybody in it has one, bought or not, for as long as the round lasts.</summary>
public sealed partial class CityGame
{
    bool BarFor(int player) => _round is { Of.Bars: true } r && (uint)player < Party.Players && r.In[player];
    /// <summary>The driven car has one.</summary>
    internal bool HasBar => Barred(_driven) || BarFor(Me);

    /// <summary>What can be seen on a car of this player, and in the shop for mods also what is marked there.</summary>
    internal Extras Shows(int car) => new(Carries(car), car == _driven && (HasBar || _modMenu.Open) || Barred(car));
    /// <summary>And on that of another one.</summary>
    Extras Shows(int player, Other o) => o.On with { Bar = o.On.Bar || BarFor(player) };

    /// <summary>A hit as the car feels it, with the bar that it has.</summary>
    Blow Felt(in Blow b) => HasBar ? b with { Speed = b.Speed * RamBar.Share(new(b.Way.X, b.Way.Y), b.Met) } : b;
}
