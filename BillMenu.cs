using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using static CityCelTest.Panels;
using KeyboardState = Microsoft.Xna.Framework.Input.KeyboardState;
using Key = Microsoft.Xna.Framework.Input.Keys;

namespace CityCelTest;

/// <summary>What the gas station and the repair shop show: one thing to pay for, a bar that says how much of it there is, and the price.</summary>
public sealed class BillMenu : ShopPanel
{
    public enum Order { None, Pay, Leave }
    /// <summary>Has: how full the bar is, 0 to 1. Adds: how much more of it paying brings, or if it is below 0, takes away. Costs: 0 when there is nothing to do, and then Done says so. Free: there is something to do, and it costs nothing.</summary>
    public readonly record struct Bill(string Measure, string Value, float Has, float Adds, string Service, string Rate, string Pay, long Costs, string Done, bool Free = false, int Off = 0, string Was = "");

    /// <summary>MOCK for issue 104, not for main: which of the three looks of the gas station's own price is shown, 0 for none.</summary>
    internal static int Look;

    const float High = 24;
    TextRuntime _measure = null!, _value = null!, _service = null!, _costs = null!, _rate = null!, _left = null!, _rest = null!, _pay = null!;
    RectangleRuntime _bar = null!, _change = null!;
    Bill _bill;
    long _money;

    public void Show(string title, string car, Bill bill, long money, Palette colors)
    {
        var all = Begin(title, Look == 2 ? 324 : 300, money, colors);
        MockPrice(all, bill, colors);
        Say(all, 30, 34, 25, Color.White, car);
        (_measure, _value) = (Say(all, 30, 80, 17, colors["chrome"].Mid), Say(all, -30, 80, 17, Color.White, right: true));
        var bar = Bare();
        (bar.X, bar.Y, bar.Width, bar.Height) = (30, 106, Wide + 2 * Inside - 60, High);
        all.AddChild(bar);
        Fill(bar, 0, 8, Ink);
        (_bar, _change) = (Part(bar), Part(bar));
        (_service, _costs) = (Say(all, 30, 152, 25, Color.White), Say(all, -30, 152, 25, colors["yellow"].Mid, right: true));
        _rate = Say(all, 30, 184, 15, colors["chrome"].Mid);
        (_left, _rest) = (Say(all, 30, 208, 15, colors["chrome"].Mid), Say(all, -30, 208, 15, colors["chrome"].Mid, right: true));
        if (Look == 2) (_left.Y, _rest.Y) = (232, 232);
        _pay = Keys(all, ("Enter", "A", bill.Pay), ("Esc", "B", "Leave"))[0];
        Change(bill, money);
    }

    /// <summary>After paying, or when something has happened to the car.</summary>
    public void Change(Bill bill, long money)
    {
        if (bill == _bill && money == _money && _pay.Text == bill.Pay && _measure.Text == bill.Measure) return;
        (_bill, _money) = (bill, money);
        ShowMoney(money);
        bool due = bill.Costs > 0 || bill.Free, enough = bill.Costs <= money;
        (_measure.Text, _value.Text, _service.Text, _rate.Text, _pay.Text) = (bill.Measure, bill.Value, due ? bill.Service : bill.Done, due ? bill.Rate : "", bill.Pay);
        _service.Color = due ? Color.White : Green;
        _costs.Text = bill.Free ? "Free" : due ? Yen(bill.Costs) : "";
        _costs.Color = bill.Free ? Green : enough ? Colors["yellow"].Mid : Red;
        _left.Text = !due || bill.Free ? "" : enough ? "Money left after this" : "You don't have enough money";
        _rest.Text = due && enough && !bill.Free ? Yen(money - bill.Costs) : "";
        _pay.Parent!.Visible = due && enough;
        // what there is, and beside it or at its end what changes
        float stays = Math.Min(bill.Has, bill.Has + bill.Adds), all = Math.Max(bill.Has, bill.Has + bill.Adds);
        Put(_bar, 0, stays, bill.Adds < 0 ? Red : Colors["yellow"].Mid);
        Put(_change, stays, all, bill.Adds < 0 ? Red : Green);
    }

    /// <summary>MOCK for issue 104: the three looks. 1: the old price struck through beside the new one, and the percent. 2: a line of its own. 3: a badge beside the name of the station.</summary>
    void MockPrice(ContainerRuntime all, Bill bill, Palette colors)
    {
        if (Look == 1 && bill.Off > 0)
        {
            Say(all, -30, 184, 15, Green, $"{bill.Off} % off", right: true);
            var was = Say(all, -112, 184, 15, colors["chrome"].Mid, bill.Was, right: true);
            var line = new RectangleRuntime { IsFilled = true, FillColor = colors["chrome"].Mid, StrokeWidth = 0, Height = 2, Width = 6, WidthUnits = Gum.DataTypes.DimensionUnitType.RelativeToParent, X = -3, Y = 9 };
            was.AddChild(line);
        }
        if (Look == 2)
        {
            Say(all, 30, 208, 15, colors["chrome"].Mid, "Cheaper each time you buy here");
            if (bill.Off > 0) Say(all, -30, 208, 15, Green, $"{bill.Off} % off", right: true);
        }
        if (Look == 3 && bill.Off > 0)
        {
            var badge = Tab(all, 0, -22, 21, colors);
            badge.Text = $"{bill.Off} % off";
            var tab = (GraphicalUiElement)badge.Parent!;
            tab.Anchor(Gum.Wireframe.Anchor.TopRight);
            (tab.X, tab.Y) = (-22, -22);
        }
    }

    public Order Press(KeyboardState keys, KeyboardState last, PadPress push)
    {
        bool Pressed(Key k) => keys.IsKeyDown(k) && last.IsKeyUp(k);
        return Pressed(Key.Escape) || push.B ? Order.Leave : Pressed(Key.Enter) || push.A ? Order.Pay : Order.None;
    }

    /// <summary>For tests: what can be read.</summary>
    internal string Seen => $"{MoneyShown}; {_measure.Text} {_value.Text}; {_service.Text} {_costs.Text}; {_left.Text} {_rest.Text}; {Go} {(_pay.Parent!.Visible ? _pay.Text : "nothing")}";

    static RectangleRuntime Part(ContainerRuntime bar)
    {
        var part = new RectangleRuntime { CornerRadius = 4, IsFilled = true, StrokeWidth = 0, Y = 4, Height = High - 8 };
        bar.AddChild(part);
        return part;
    }

    static void Put(RectangleRuntime part, float from, float to, Color color)
    {
        const float wide = Wide + 2 * Inside - 68;
        (part.X, part.Width, part.FillColor, part.Visible) = (4 + from * wide, (to - from) * wide, color, (to - from) * wide >= 1);
    }
}
