using CarPhysics;
using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using Key = Microsoft.Xna.Framework.Input.Keys;

namespace CityCelTest;

/// <summary>The screen that G opens: every car with its name and four bars. Drawn with Gum, in the units and colors of the dashboard and with the panels of the story.</summary>
public sealed class CarMenu
{
    const float Edge = 26, Between = 12, Widest = 262, High = 232;
    static readonly Color Ink = new(26, 28, 44);
    static readonly string[] Bars = ["Speed", "Acceleration", "Off-road grip", "Weight"];

    sealed record Card(RectangleRuntime Mark, TextRuntime Name, TextRuntime[] Labels, RectangleRuntime[] Bars);
    readonly ContainerRuntime _root = Bare();
    readonly List<Card> _cards = new();
    Palette _palette = null!;

    /// <summary>After the dashboard, which starts Gum.</summary>
    public CarMenu()
    {
        _root.Dock(Dock.Fill);
        _root.Visible = false;
        _root.AddToRoot();
    }

    public bool Open => _root.Visible;
    public int Chosen { get; private set; }

    /// <summary>What a car can do, each from 0 to 1, the most that one of them has: in the order of the bars.</summary>
    public static float[][] Shares(IReadOnlyList<CarValues> cars, Handling handling)
    {
        // how it accelerates, and not its engine alone: gears and grip count too
        float Quick(CarValues v)
        {
            var car = new Car(v, new Level(), handling);
            car.Place(default, 0);
            int steps = 0;
            for (; steps < 120 * 20 && car.Latest.Speed < 50 / 3.6f; steps++) car.Advance(new(1, 0), Car.Step);
            return 1f / steps;
        }
        var all = cars.Select(v => new[] { v.TopSpeed, Quick(v), v.Grip * Math.Min(v.LooseGrip * handling.GrassGrip, 1), v.Mass }).ToArray();
        return all.Select(a => a.Select((x, i) => x / all.Max(o => o[i])).ToArray()).ToArray();
    }

    sealed class Level : IWorld
    {
        public System.Numerics.Vector2 PushOut(System.Numerics.Vector2 center, float radius) => default;
        public (float Height, Surface Surface) GroundAt(System.Numerics.Vector2 point) => (0, Surface.Road);
    }

    public void Show(IReadOnlyList<CarValues> cars, Handling handling, int driven, Palette palette)
    {
        _palette = palette;
        for (int i = _root.Children.Count - 1; i >= 0; i--) ((GraphicalUiElement)_root.Children[i]).Parent = null;
        _cards.Clear();
        _root.Visible = true;
        float room = _root.AbsoluteWidth - 2 * Edge - 28, wide = Math.Min((room - Between * (cars.Count - 1)) / cars.Count, Widest);

        var all = Bare();
        (all.Width, all.Height) = (2 * Edge + cars.Count * (wide + Between) - Between, High + 88);
        all.Anchor(Anchor.Center);
        _root.AddChild(all);
        Fill(all, 0, 16, Ink);
        Fill(all, 4, 13, _palette["chrome"].Mid);
        Fill(all, 9, 9, Ink);
        Fill(all, 11, 8, _palette["indigo"].Shade);
        var tab = Bare();
        (tab.X, tab.Y, tab.Width, tab.WidthUnits, tab.Height) = (22, -22, 48, DimensionUnitType.RelativeToChildren, 44);
        all.AddChild(tab);
        Fill(tab, 0, 10, Ink);
        Fill(tab, 4, 7, _palette["orange"].Mid);
        var title = Text("Choose a car", 24, Ink);
        tab.AddChild(title);
        title.Anchor(Anchor.Center);
        var foot = Text("A, D: choose     Enter: drive it     G: close", 15, _palette["chrome"].Mid);
        all.AddChild(foot);
        foot.Anchor(Anchor.Bottom);
        foot.Y = -20;

        var shares = Shares(cars, handling);
        for (int i = 0; i < cars.Count; i++) _cards.Add(Make(all, Edge + i * (wide + Between), wide, cars[i], shares[i]));
        Choose(driven);
    }

    Card Make(ContainerRuntime all, float x, float wide, CarValues car, float[] shares)
    {
        var card = Bare();
        (card.X, card.Y, card.Width, card.Height) = (x, 36, wide, High);
        all.AddChild(card);
        var mark = Fill(card, 0, 10, _palette["orange"].Mid);
        var name = Text(car.Name.Replace('_', ' '), 23, Color.White);
        (name.X, name.Y) = (16, 13);
        card.AddChild(name);
        var labels = new TextRuntime[Bars.Length];
        var bars = new RectangleRuntime[Bars.Length];
        for (int i = 0; i < Bars.Length; i++)
        {
            float y = 54 + i * 43;
            labels[i] = Text(Bars[i], 15, Color.White);
            (labels[i].X, labels[i].Y) = (16, y);
            card.AddChild(labels[i]);
            const float thick = 14;
            card.AddChild(new RectangleRuntime { X = 16, Y = y + 20, Width = wide - 32, Height = thick, CornerRadius = 5, IsFilled = true, FillColor = Ink, StrokeWidth = 0 });
            bars[i] = new RectangleRuntime { X = 19, Y = y + 23, Width = Math.Max((wide - 38) * shares[i], 6), Height = thick - 6, CornerRadius = 3, IsFilled = true, FillColor = _palette["yellow"].Mid, StrokeWidth = 0 };
            card.AddChild(bars[i]);
        }
        return new(mark, name, labels, bars);
    }

    public void Close() => _root.Visible = false;

    /// <summary>Whether the car that is marked now shall be driven. right: one to the right, left: one to the left.</summary>
    public bool Keys(Func<Key, bool> pressed, bool left, bool right, bool enter)
    {
        int by = (right || pressed(Key.D) || pressed(Key.Right) ? 1 : 0) - (left || pressed(Key.A) || pressed(Key.Left) ? 1 : 0);
        if (by != 0) Choose((Chosen + by + _cards.Count) % _cards.Count);
        return enter || pressed(Key.Enter);
    }

    internal void Choose(int car)
    {
        Chosen = car;
        for (int i = 0; i < _cards.Count; i++)
        {
            bool on = i == car;
            _cards[i].Mark.FillColor = on ? _palette["orange"].Mid : _palette["indigo"].Mid;
            foreach (var t in _cards[i].Labels.Append(_cards[i].Name)) t.Color = on ? Ink : Color.White;
        }
    }

    static ContainerRuntime Bare() => new() { HasEvents = false };

    static RectangleRuntime Fill(ContainerRuntime parent, float inside, float round, Color color)
    {
        var r = new RectangleRuntime { CornerRadius = round, IsFilled = true, FillColor = color, StrokeWidth = 0 };
        r.Dock(Dock.Fill);
        (r.Width, r.Height) = (-2 * inside, -2 * inside);
        parent.AddChild(r);
        return r;
    }

    static TextRuntime Text(string text, int size, Color color) => new()
    {
        Font = "Arial", IsBold = true, FontSize = size, Color = color, Text = text,
        WidthUnits = DimensionUnitType.RelativeToChildren, HeightUnits = DimensionUnitType.RelativeToChildren, Width = 0, Height = 0,
    };
}
