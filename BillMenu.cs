using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using static CityCelTest.Panels;
using KeyboardState = Microsoft.Xna.Framework.Input.KeyboardState;
using Key = Microsoft.Xna.Framework.Input.Keys;

namespace CityCelTest;

/// <summary>
/// What the gas station and the repair shop show: one thing to pay for, a bar that says how much of it there is and what paying changes, the total, the price of one,
/// and the money after it.
/// </summary>
public sealed class BillMenu : ShopPanel
{
    public enum Order { None, Pay, Leave }
    /// <summary>
    /// Has: how full the bar is, 0 to 1. Adds: how much more of it paying brings, or if it is below 0, takes away, and Change says so under that part. Each: what the price is for,
    /// and Price that price. Off: so many percent less than usual for this player, and then Was is the usual price; nothing of it shows while both are the same in whole yen. Costs: 0 when there is nothing to do, and then Done says so.
    /// Free: there is something to do, and it costs nothing. Short: why the money doesn't buy all of it, or "".
    /// </summary>
    public readonly record struct Bill(string Measure, string Value, float Has, float Adds, string Change, string Service, string Each, string Price, string Pay, long Costs, string Done,
        bool Free = false, int Off = 0, string Was = "", string Short = "");

    const float Full = Wide + 2 * Inside, Left = 30, BarTop = 60, BarHigh = 28, BarWide = Full - 2 * Left - 8;
    TextRuntime _measure = null!, _value = null!, _change = null!, _service = null!, _costs = null!, _each = null!, _off = null!, _was = null!, _price = null!, _left = null!, _rest = null!, _pay = null!;
    RectangleRuntime _has = null!, _around = null!;
    ContainerRuntime _part = null!;
    readonly List<RectangleRuntime> _stripes = [];
    Bill _bill;
    long _money;

    public void Show(string title, Bill bill, long money, Palette colors)
    {
        Color quiet = colors["chrome"].Mid;
        var all = Begin(title, 284, money, colors);
        (_measure, _value) = (Say(all, Left, 34, 17, quiet), Say(all, -Left, 34, 17, Color.White, right: true));
        var bar = Bare();
        (bar.X, bar.Y, bar.Width, bar.Height) = (Left, BarTop, Full - 2 * Left, BarHigh);
        all.AddChild(bar);
        Fill(bar, 0, 8, Ink);
        bar.AddChild(_has = new() { CornerRadius = 4, IsFilled = true, FillColor = Color.White, StrokeWidth = 0, X = 4, Y = 4, Height = BarHigh - 8 });
        // what paying changes: hatched, with a line around it
        _part = Bare();
        (_part.Y, _part.Height, _part.ClipsChildren) = (4, BarHigh - 8, true);
        bar.AddChild(_part);
        _stripes.Clear();
        for (float x = -20; x < BarWide + 20; x += 9)
        {
            _stripes.Add(new() { IsFilled = true, StrokeWidth = 0, X = x, Y = BarHigh - 8, Width = 40, Height = 3, Rotation = 45 });
            _part.AddChild(_stripes[^1]);
        }
        bar.AddChild(_around = new() { CornerRadius = 4, IsFilled = false, StrokeWidth = 3, Y = 4, Height = BarHigh - 8 });
        _change = Say(all, 0, BarTop + BarHigh + 4, 17, Green);
        _change.XOrigin = RenderingLibrary.Graphics.HorizontalAlignment.Center;
        (_service, _costs) = (Say(all, Left, 126, 24, Color.White), Say(all, -Left, 126, 24, colors["yellow"].Mid, right: true));
        _each = Say(all, Left, 162, 17, quiet);
        var row = Row(all, 22, 12);
        row.Anchor(Anchor.TopRight);
        (row.X, row.Y) = (-Left, 162);
        // the usual price is red until Gum can strike text through: https://github.com/vchelaru/CityCelTest/issues/107
        (_off, _was, _price) = (Say(row, 0, 0, 17, Green), Say(row, 0, 0, 17, Red), Say(row, 0, 0, 17, colors["yellow"].Mid));
        (_left, _rest) = (Say(all, Left, 188, 17, quiet), Say(all, -Left, 188, 17, Color.White, right: true));
        _pay = Keys(all, ("Enter", "A", bill.Pay), ("Esc", "B", "Leave"))[0];
        Change(bill, money);
    }

    /// <summary>After paying, or when something has happened to the car.</summary>
    public void Change(Bill bill, long money)
    {
        if (bill == _bill && money == _money && _measure.Text == bill.Measure) return;
        (_bill, _money) = (bill, money);
        ShowMoney(money);
        bool due = bill.Costs > 0 || bill.Free, enough = bill.Costs <= money, less = due && bill.Off > 0 && bill.Price != bill.Was;
        (_measure.Text, _value.Text, _service.Text, _pay.Text) = (bill.Measure, bill.Value, due ? bill.Service : bill.Done, bill.Pay);
        _service.Color = due ? Color.White : Green;
        _costs.Text = bill.Free ? "Free" : due ? Yen(bill.Costs) : "";
        _costs.Color = bill.Free ? Green : enough ? Colors["yellow"].Mid : Red;
        (_each.Text, _price.Text, _off.Text, _was.Text) = (due ? bill.Each : "", due ? bill.Price : "", less ? $"{bill.Off} % off" : "", less ? bill.Was : "");
        (_off.Visible, _was.Visible) = (less, less);
        bool lacks = due && !bill.Free && (!enough || bill.Short != "");
        _left.Text = !due || bill.Free ? "" : !enough ? "You don't have enough money" : bill.Short != "" ? bill.Short : "Money after";
        _left.Color = lacks ? Red : Colors["chrome"].Mid;
        _rest.Text = due && enough && !bill.Free ? Yen(money - bill.Costs) : "";
        _pay.Parent!.Visible = due && enough;
        // what there is, and after it what changes
        float from = Math.Min(bill.Has, bill.Has + bill.Adds) * BarWide, to = Math.Max(bill.Has, bill.Has + bill.Adds) * BarWide, gap = from >= 1 ? 2 : 0;
        Color color = bill.Adds < 0 ? Red : Green;
        (_has.Width, _has.Visible) = (from, from >= 1);
        (_part.X, _part.Width) = (4 + from + gap, Math.Max(to - from - gap, 4));
        (_around.X, _around.Width, _around.StrokeColor) = (_part.X, _part.Width, color);
        foreach (var stripe in _stripes) stripe.FillColor = color;
        _part.Visible = _around.Visible = _change.Visible = due && bill.Adds != 0;
        (_change.Text, _change.Color, _change.X) = (bill.Change, color, Math.Clamp(Left + 4 + (from + to) / 2, Left + 38, Full - Left - 38));
    }

    public Order Press(KeyboardState keys, KeyboardState last, PadPress push)
    {
        bool Pressed(Key k) => keys.IsKeyDown(k) && last.IsKeyUp(k);
        return Pressed(Key.Escape) || push.B ? Order.Leave : Pressed(Key.Enter) || push.A ? Order.Pay : Order.None;
    }

    /// <summary>For tests: what can be read. After the keys the part of the bar that changes, and the line of the price; behind a usual price its color and what lies over it.</summary>
    internal string Seen => $"{MoneyShown}; {_measure.Text} {_value.Text}; {_service.Text} {_costs.Text}; {_left.Text} {_rest.Text}; {Go} {(_pay.Parent!.Visible ? _pay.Text : "nothing")}; " +
        $"bar {(_part.Visible ? _change.Text : "")}; {string.Join(' ', new[] { _each, _off, _was, _price }.Where(t => t.Visible && t.Text != "").Select(t => t.Text))}" +
        (_was.Visible ? $"; usual {(_was.Color == Red ? "red" : _was.Color.ToString())}, {_was.Children.Count} over it" : "");
}
