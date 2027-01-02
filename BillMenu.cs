using Gum;
using Gum.DataTypes;
using Gum.Managers;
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
public sealed class BillMenu(MoneyCount count) : ShopPanel(count)
{
    public enum Order { None, Pay, Leave }
    /// <summary>
    /// Has: how full the bar is, 0 to 1. Adds: how much more of it paying brings, or if it is below 0, takes away, and Change says so under that part. Each: what the price of one is for,
    /// and Price that price, or "" for a bill that shows its total only. Off: so many percent less than usual for this player, and then Was is the usual price of one, or without Each
    /// the usual total; nothing of it shows while both are the same in whole yen. Costs: 0 when there is nothing to do, and then Done says so.
    /// Free: there is something to do, and it costs nothing. Short: why the money doesn't buy all of it, or "".
    /// </summary>
    public readonly record struct Bill(string Measure, string Value, float Has, float Adds, string Change, string Service, string Each, string Price, string Pay, long Costs, string Done,
        bool Free = false, int Off = 0, string Was = "", string Short = "");

    const float Full = Wide + 2 * Inside, Left = 30, BarHigh = 28, BarWide = Full - 2 * Left - 8;
    TextRuntime _measure = null!, _value = null!, _change = null!, _service = null!, _costs = null!, _each = null!, _off = null!, _was = null!, _price = null!, _offAll = null!, _wasAll = null!, _left = null!, _rest = null!, _pay = null!;
    RectangleRuntime _has = null!, _around = null!;
    ContainerRuntime _part = null!, _all = null!;
    readonly List<RectangleRuntime> _stripes = [];
    Bill _bill;
    long _money;

    public void Show(string title, Bill bill, long money, Palette colors)
    {
        Color quiet = Chrome(colors);
        // the window is as high as its lines, which stand under each other, and a line that says nothing takes no room
        Fills = false;
        _all = Begin(title, 0, money, colors);
        var lines = Bare();
        (_all.HeightUnits, lines.Y, lines.Width, lines.Height, lines.HeightUnits, lines.ChildrenLayout) = (DimensionUnitType.RelativeToChildren, 34, Full, 0, DimensionUnitType.RelativeToChildren, ChildrenLayout.TopToBottomStack);
        _all.AddChild(lines);
        ContainerRuntime Line(float high)
        {
            var line = Bare();
            (line.Width, line.Height) = (Full, high);
            lines.AddChild(line);
            return line;
        }
        var all = Line(26);
        (_measure, _value) = (Say(all, Left, 0, Size.Label, quiet), Say(all, -Left, 0, Size.Label, Color.White, right: true));
        all = Line(66);
        var bar = Bare();
        (bar.X, bar.Width, bar.Height) = (Left, Full - 2 * Left, BarHigh);
        all.AddChild(bar);
        Fill(bar, 0, Corner.Bar, Ink);
        // the parts are one shape: a corner is round only at an end of the bar, see Change
        bar.AddChild(_has = new() { CornerRadius = 0, IsFilled = true, FillColor = Color.White, StrokeWidth = 0, X = 4, Y = 4, Height = BarHigh - 8 });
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
        bar.AddChild(_around = new() { CornerRadius = 0, IsFilled = false, StrokeWidth = 3, Y = 4, Height = BarHigh - 8 });
        _change = Say(all, 0, BarHigh + 4, Size.Label, Green);
        _change.XOrigin = RenderingLibrary.Graphics.HorizontalAlignment.Center;
        ContainerRuntime Right(ContainerRuntime line, float high)
        {
            var row = Row(line, high, 12);
            row.Anchor(Anchor.TopRight);
            row.X = -Left;
            return row;
        }
        all = Line(36);
        _service = Say(all, Left, 0, Size.Row, Color.White);
        var total = Right(all, 30);
        all = Line(26);
        _each = Say(all, Left, 0, Size.Label, quiet);
        var one = Right(all, 22);
        // a discount stands beside the price it lowers: the total, or the price of one under it.
        // The usual price is red until Gum can strike text through: https://github.com/vchelaru/CityCelTest/issues/107
        (_offAll, _wasAll, _costs) = (Say(total, 0, 7, Size.Label, Green), Say(total, 0, 7, Size.Label, Red), Say(total, 0, 0, Size.Row, Yellow(colors)));
        (_off, _was, _price) = (Say(one, 0, 0, Size.Label, Green), Say(one, 0, 0, Size.Label, Red), Say(one, 0, 0, Size.Label, Yellow(colors)));
        all = Line(26);
        (_left, _rest) = (Say(all, Left, 0, Size.Label, quiet), Say(all, -Left, 0, Size.Label, Color.White, right: true));
        _pay = Keys(Line(70), ("Enter", "A", bill.Pay), ("Esc", "B", "Leave"))[0];
        Change(bill, money);
    }

    /// <summary>After paying, or when something has happened to the car.</summary>
    public void Change(Bill bill, long money)
    {
        ShowMoney(money);
        if (Fills) { _after = (bill, money); return; }
        if (bill == _bill && money == _money && _measure.Text == bill.Measure) return;
        (_bill, _money) = (bill, money);
        bool due = bill.Costs > 0 || bill.Free, enough = bill.Costs <= money, ofOne = bill.Each != "", less = due && bill.Off > 0 && (ofOne ? bill.Price : Yen(bill.Costs)) != bill.Was;
        (_measure.Text, _value.Text, _service.Text, _pay.Text) = (bill.Measure, bill.Value, due ? bill.Service : bill.Done, bill.Pay);
        _service.Color = due ? Color.White : Green;
        _costs.Text = bill.Free ? "Free" : due ? Yen(bill.Costs) : "";
        _costs.Color = bill.Free ? Green : enough ? Yellow(Colors) : Red;
        (_each.Text, _price.Text) = (due ? bill.Each : "", due ? bill.Price : "");
        foreach (var (off, was, here) in new[] { (_off, _was, less && ofOne), (_offAll, _wasAll, less && !ofOne) })
            (off.Text, was.Text, off.Visible, was.Visible) = (here ? $"{bill.Off} % off" : "", here ? bill.Was : "", here, here);
        bool lacks = due && !bill.Free && (!enough || bill.Short != "");
        _left.Text = !due || bill.Free ? "" : !enough ? "You don't have enough money" : bill.Short != "" ? bill.Short : "Money after";
        _left.Color = lacks ? Red : Chrome(Colors);
        _rest.Text = due && enough && !bill.Free ? Yen(money - bill.Costs) : "";
        (_each.Parent!.Visible, _left.Parent!.Visible) = (_each.Text != "", _left.Text != "");
        _pay.Parent!.Visible = due && enough;
        // what there is, and after it what changes
        float from = Math.Min(bill.Has, bill.Has + bill.Adds) * BarWide, to = Math.Max(bill.Has, bill.Has + bill.Adds) * BarWide;
        Color color = bill.Adds < 0 ? Red : Green;
        Bar(from, to, due && bill.Adds != 0, color);
        _change.Visible = due && bill.Adds != 0;
        (_change.Text, _change.Color, _change.X) = (bill.Change, color, Math.Clamp(Left + 4 + (from + to) / 2, Left + 38, Full - Left - 38));
    }

    /// <summary>The white part up to from, and if it shows the hatched part from there to to, in units of the bar.</summary>
    void Bar(float from, float to, bool shown, Color color)
    {
        float gap = from >= 1 ? 2 : 0;
        (_has.Width, _has.Visible) = (from, from >= 1);
        (_part.X, _part.Width) = (4 + from + gap, Math.Max(to - from - gap, 4));
        (_around.X, _around.Width, _around.StrokeColor) = (_part.X, _part.Width, color);
        // round only where a part ends the bar; where two parts meet, or the bar goes on empty, the edge is straight
        Ends(_has, Corner.BarEnd, shown || from < BarWide - .5f ? 0 : Corner.BarEnd);
        Ends(_around, from >= 1 ? 0 : Corner.BarEnd, to >= BarWide - .5f ? Corner.BarEnd : 0);
        foreach (var stripe in _stripes) stripe.FillColor = color;
        _part.Visible = _around.Visible = shown;
    }

    float _filled, _fillTo;
    (Bill Bill, long Money) _after;
    /// <summary>What was paid for comes: the white part grows into the hatched one, and until it is there the panel shows the bill that was paid, without a key to pay.</summary>
    internal bool Fills { get; private set; }

    /// <summary>The bill on the screen was paid. What Change brings from now on shows when the bar has filled.</summary>
    public void Paid()
    {
        if (_bill.Adds <= 0) return;
        (Fills, _filled, _fillTo, _after) = (true, _bill.Has, _bill.Has + _bill.Adds, (_bill, _money));
        _pay.Parent!.Visible = false;
    }

    /// <summary>How full the white part is so many seconds later, on its way from has to to: Panels.BarFills of the bar each second, and never past.</summary>
    internal static float Filled(float has, float to, double seconds) => Math.Min(has + (float)(Panels.BarFills * seconds), to);

    protected override void Step(double seconds)
    {
        if (!Fills) return;
        _filled = Filled(_filled, _fillTo, seconds);
        float from = _filled * BarWide, to = _fillTo * BarWide;
        Bar(from, to, to - from >= 7, Green);                            // the hatched part with its line around it needs that much
        if (_filled < _fillTo) return;
        Fills = false;
        Change(_after.Bill, _after.Money);
    }

    static void Ends(RectangleRuntime part, float left, float right) =>
        (part.CustomRadiusTopLeft, part.CustomRadiusBottomLeft, part.CustomRadiusTopRight, part.CustomRadiusBottomRight) = (left, left, right, right);

    public Order Press(KeyboardState keys, KeyboardState last, PadPress push)
    {
        bool Pressed(Key k) => keys.IsKeyDown(k) && last.IsKeyUp(k);
        return Pressed(Key.Escape) || push.B ? Order.Leave : !Fills && (Pressed(Key.Enter) || push.A) ? Order.Pay : Order.None;
    }

    /// <summary>
    /// For tests: what can be read. The total with a discount before it; after the keys the part of the bar that changes, and the line of the price of one; behind a usual price its color
    /// and what lies over it. Then how high the window is, and the parts of the bar that show, each from where to where in it and how round its left and right end are.
    /// </summary>
    internal string Seen
    {
        get
        {
            static string Line(params TextRuntime[] texts) => string.Join(' ', texts.Where(t => t.Visible && t.Text != "").Select(t => t.Text));
            static string Part(string name, RectangleRuntime p) => FormattableString.Invariant($"{name} {p.X - 4:0}-{p.X - 4 + p.Width:0} round {p.CustomRadiusTopLeft}|{p.CustomRadiusTopRight}");
            var usual = _was.Visible ? _was : _wasAll.Visible ? _wasAll : null;
            return $"{MoneyShown}; {_measure.Text} {_value.Text}; {Line(_service, _offAll, _wasAll, _costs)}; {_left.Text} {_rest.Text}; {Go} {(_pay.Parent!.Visible ? _pay.Text : "nothing")}; " +
                $"bar {(_part.Visible ? _change.Text : "")}; {Line(_each, _off, _was, _price)}" + (usual != null ? $"; usual {(usual.Color == Red ? "red" : usual.Color.ToString())}, {usual.Children.Count} over it" : "") +
                FormattableString.Invariant($"; high {_all.GetAbsoluteHeight():0}") + $"; shape of {BarWide:0}:{(_has.Visible ? Part(" white", _has) : "")}{(_around.Visible ? Part(" part", _around) : "")}";
        }
    }
}
