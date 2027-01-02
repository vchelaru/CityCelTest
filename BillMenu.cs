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
    public readonly record struct Bill(string Measure, string Value, float Has, float Adds, string Service, string Rate, string Pay, long Costs, string Done, bool Free = false, int Off = 0, string Was = "", double Liters = 0, double Tank = 0, double Buys = 0, int Each = 0, bool Short = false);

    /// <summary>MOCK, not for main: which of the four new looks of the gas station's panel is shown, 0 for today's.</summary>
    internal static int Look;

    const float High = 24;
    TextRuntime _measure = null!, _value = null!, _service = null!, _costs = null!, _rate = null!, _left = null!, _rest = null!, _pay = null!;
    RectangleRuntime _bar = null!, _change = null!;
    Bill _bill;
    long _money;
    string _title = "";

    public void Show(string title, string car, Bill bill, long money, Palette colors)
    {
        _title = title;
        if (Look > 0) { Mock(bill, money, colors); return; }
        var all = Begin(title, 300, money, colors);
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
        _pay = Keys(all, ("Enter", "A", bill.Pay), ("Esc", "B", "Leave"))[0];
        Change(bill, money);
    }

    /// <summary>After paying, or when something has happened to the car.</summary>
    public void Change(Bill bill, long money)
    {
        if (Look > 0) { Mock(bill, money, Colors); return; }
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

    // ---- MOCK, not for main: four looks of the gas station's panel. 1 the gauge, 2 one bar, 3 numbers only, 4 the receipt.
    const float Full = Wide + 2 * Inside, Left = 30;
    static string L(double liters) => FormattableString.Invariant($"{liters:0.0} L");

    void Mock(Bill b, long money, Palette colors)
    {
        bool due = b.Costs > 0, enough = b.Costs <= money, buy = due && enough;
        Color quiet = colors["chrome"].Mid;
        var all = Begin(_title, Look switch { 1 => 352, 2 => 284, 3 => b.Short || due && !enough ? 208 : 182, _ => 252 }, money, colors, Look == 3 && buy ? "−" + Yen(b.Costs) : null);
        string has = L(b.Liters), adds = "+" + L(b.Buys), after = FormattableString.Invariant($"{b.Liters + b.Buys:0.#} L");
        if (Look == 1)
        {
            const float cx = Full / 2, cy = 140, r = 100;
            Gauge(all, cx, cy, r, b, colors);
            var row = Row(all, 24, 14);
            row.Anchor(Gum.Wireframe.Anchor.Top);
            row.Y = cy + 18;
            Say(row, 0, 0, 17, Color.White, has);
            if (due) Say(row, 0, 0, 17, Green, adds);
            Tail(all, 200, b, money, b.Short ? "Fill " + L(b.Buys) : "Fill the tank", true, true);
        }
        else if (Look == 2)
        {
            Say(all, Left, 34, 17, quiet, "Gas");
            Say(all, -Left, 34, 17, Color.White, FormattableString.Invariant($"{b.Liters:0.0} of {b.Tank:0} L"), right: true);
            const float wide = Full - 2 * Left, top = 60, high = 28;
            var bar = Bare();
            (bar.X, bar.Y, bar.Width, bar.Height) = (Left, top, wide, high);
            all.AddChild(bar);
            Fill(bar, 0, 8, Ink);
            float inner = wide - 8, from = (float)(b.Liters / b.Tank) * inner, to = (float)((b.Liters + b.Buys) / b.Tank) * inner;
            if (from >= 1) bar.AddChild(new RectangleRuntime { CornerRadius = 4, IsFilled = true, FillColor = Color.White, StrokeWidth = 0, X = 4, Y = 4, Width = from, Height = high - 8 });
            if (due)
            {
                var part = Bare();
                (part.X, part.Y, part.Width, part.Height, part.ClipsChildren) = (4 + from + 2, 4, Math.Max(to - from - 2, 4), high - 8, true);
                bar.AddChild(part);
                for (float x = -20; x < part.Width + 20; x += 9)
                    part.AddChild(new RectangleRuntime { IsFilled = true, FillColor = Green, StrokeWidth = 0, X = x, Y = high - 8, Width = 40, Height = 3, Rotation = 45 });
                bar.AddChild(new RectangleRuntime { CornerRadius = 4, IsFilled = false, StrokeColor = Green, StrokeWidth = 3, X = part.X, Y = 4, Width = part.Width, Height = high - 8 });
                var plus = Say(all, Math.Clamp(Left + 4 + (from + to) / 2, Left + 38, Full - Left - 38), top + high + 4, 17, Green, adds);
                plus.XOrigin = RenderingLibrary.Graphics.HorizontalAlignment.Center;
            }
            Tail(all, 126, b, money, b.Short ? "Fill " + L(b.Buys) : "Fill the tank", true, true);
        }
        else if (Look == 3)
        {
            Say(all, Left, 34, 17, quiet, "Gas");
            Tail(all, 58, b, money, $"{has} → {after}", true, false);
        }
        else
        {
            Say(all, Left, 34, 17, quiet, "In the tank");
            Say(all, -Left, 34, 17, Color.White, has, right: true);
            Say(all, Left, 60, 17, quiet, "Fill");
            Say(all, -Left, 60, 17, due ? Green : Color.White, due ? adds : "Full", right: true);
            Rate(all, 86, b, colors);
            all.AddChild(new RectangleRuntime { IsFilled = true, FillColor = quiet, StrokeWidth = 0, X = Left, Y = 118, Width = Full - 2 * Left, Height = 2 });
            Tail(all, 130, b, money, "Total", false, true);
        }
        if (buy) Keys(all, ("Enter", "A", "Buy"), ("Esc", "B", "Leave")); else Keys(all, ("Esc", "B", "Leave"));
    }

    /// <summary>The price: what is bought and its total, the price of a liter, and whether the money is enough.</summary>
    void Tail(ContainerRuntime all, float y, Bill b, long money, string main, bool rate, bool after)
    {
        bool due = b.Costs > 0, enough = b.Costs <= money;
        Color quiet = Colors["chrome"].Mid;
        if (!due) { Say(all, Left, y, 24, Green, b.Done); return; }
        Say(all, Left, y, 24, Color.White, main);
        Say(all, -Left, y, 24, enough ? Colors["yellow"].Mid : Red, Yen(b.Costs), right: true);
        y += 36;
        if (rate) { Rate(all, y, b, Colors); y += 26; }
        if (!enough) Say(all, Left, y, 17, Red, "Not enough money");
        else if (b.Short) Say(all, Left, y, 17, Red, "Not enough for a full tank");
        else if (after) Say(all, Left, y, 17, quiet, "Money after");
        if (enough && after) Say(all, -Left, y, 17, Color.White, Yen(money - b.Costs), right: true);
    }

    /// <summary>What a liter costs the player here, and beside it the usual price struck through and the percent off.</summary>
    void Rate(ContainerRuntime all, float y, Bill b, Palette colors)
    {
        Color quiet = colors["chrome"].Mid;
        Say(all, Left, y, 17, quiet, "A liter");
        var row = Row(all, 22, 12);
        row.Anchor(Gum.Wireframe.Anchor.TopRight);
        (row.X, row.Y) = (-Left, y);
        if (b.Off > 0)
        {
            Say(row, 0, 0, 17, Green, $"{b.Off} % off");
            var was = Say(row, 0, 0, 17, quiet, b.Was);
            was.AddChild(new RectangleRuntime { IsFilled = true, FillColor = quiet, StrokeWidth = 0, Height = 2, Width = 6, WidthUnits = Gum.DataTypes.DimensionUnitType.RelativeToParent, X = -3, Y = 10 });
        }
        Say(row, 0, 0, 17, colors["yellow"].Mid, $"¥{b.Each}");
    }

    /// <summary>As the gas dial of the car, from E to F: the needle at what is in the tank, and an arc from there for what is bought.</summary>
    void Gauge(ContainerRuntime all, float cx, float cy, float r, Bill b, Palette colors)
    {
        static float Angle(double share) => 180 - 180 * (float)Math.Clamp(share, 0, 1);
        float has = Angle(b.Liters / b.Tank), to = Angle((b.Liters + b.Buys) / b.Tank);
        void Arc(float radius, float start, float sweep, float thick, Color color) =>
            all.AddChild(new ArcRuntime { X = cx - radius, Y = cy - radius, Width = radius * 2, Height = radius * 2, StartAngle = start, SweepAngle = sweep, Thickness = thick, Color = color });
        (float X, float Y) At(float degrees, float radius) => (cx + MathF.Cos(MathHelper.ToRadians(degrees)) * radius, cy - MathF.Sin(MathHelper.ToRadians(degrees)) * radius);
        Arc(r, 0, 180, 18, colors["indigo"].Mid);
        if (b.Costs > 0) Arc(r, to, has - to, 18, Green);
        for (int i = 1; i <= 3; i++)
        {
            var tick = new RectangleRuntime { Width = i % 2 == 0 ? 13 : 7, Height = i % 2 == 0 ? 4 : 2.5f, XOrigin = RenderingLibrary.Graphics.HorizontalAlignment.Left, YOrigin = RenderingLibrary.Graphics.VerticalAlignment.Center, IsFilled = true, FillColor = Color.White, StrokeWidth = 0, Rotation = 180 - i * 45 };
            (tick.X, tick.Y) = At(180 - i * 45, r - 26);
            all.AddChild(tick);
        }
        foreach (var (name, at) in new[] { ("E", 180f), ("F", 0f) })
        {
            var letter = Say(all, 0, 0, 17, Color.White, name);
            (letter.XOrigin, letter.YOrigin) = (RenderingLibrary.Graphics.HorizontalAlignment.Center, RenderingLibrary.Graphics.VerticalAlignment.Center);
            (letter.X, letter.Y) = (At(at, r).X, cy + 14);
        }
        var needle = new RectangleRuntime { Width = r - 32, Height = 8.5f, XOrigin = RenderingLibrary.Graphics.HorizontalAlignment.Left, YOrigin = RenderingLibrary.Graphics.VerticalAlignment.Center, IsFilled = true, FillColor = colors["orange"].Mid, StrokeColor = Ink, StrokeWidth = 1.5f, CornerRadius = 4, X = cx, Y = cy, Rotation = has };
        all.AddChild(needle);
        foreach (var (radius, color) in new[] { (12f, Ink), (8f, colors["chrome"].Mid) })
            all.AddChild(new CircleRuntime { X = cx - radius, Y = cy - radius, Width = radius * 2, Height = radius * 2, IsFilled = true, FillColor = color, StrokeWidth = 0 });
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
