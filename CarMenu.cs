using CarPhysics;
using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Forms.DefaultVisuals.V3;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using PlanePhysics;
using static CityCelTest.Panels;
using KeyboardState = Microsoft.Xna.Framework.Input.KeyboardState;
using Key = Microsoft.Xna.Framework.Input.Keys;

namespace CityCelTest;

/// <summary>
/// The screen that G opens: every car, and the plane after them, with its picture, its name and four bars. Drawn with Gum, in the units and colors of the dashboard. Four cards beside each other, and with more cars more rows.
/// From the third row on it scrolls down.
/// </summary>
public sealed class CarMenu
{
    const int Across = 4, Rows = 2;                                             // that are in view
    const float Edge = 26, Between = 12, Widest = 262, High = 250, Bar = 24, Next = 38;      // Next: how much of what comes below shows, with the gap
    const float Inside = 12, Pictured = 40, Lines = 157, Line = 22, Thick = 12, Labels = 104;      // of a card: its edge, where the picture and the lines with the bars begin, and the room for their names
    static readonly string[] Bars = ["Speed", "Acceleration", "Off-road grip", "Weight"];

    sealed record Card(ContainerRuntime Box, RectangleRuntime Mark, TextRuntime Name, TextRuntime[] Labels, SpriteRuntime? Picture);
    readonly ContainerRuntime _root = Bare();
    readonly List<Card> _cards = new();
    Palette _palette = null!;
    bool _clicked;                                                              // on the car that is marked
    ScrollViewer _grid = null!;
    TextRuntime _foot = null!;
    bool _buttons;
    (CarValues[] Cars, Handling Handling, Palette Palette, float Room)? _made;

    /// <summary>After the dashboard, which starts Gum.</summary>
    public CarMenu()
    {
        _root.Dock(Dock.Fill);
        _root.Visible = false;
        _root.AddToRoot();
    }

    public bool Open => _root.Visible;
    public int Chosen { get; private set; }

    /// <summary>What a car can do, each from 0 to 1, the most that one of them has: in the order of the bars. The last is the plane.</summary>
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
        var all = cars.Select(v => new[] { v.TopSpeed, Quick(v), v.Grip * Math.Min(v.LooseGrip * handling.GrassGrip, 1), v.Mass }).Append(OfPlane(PlaneValues.Cessna172)).ToArray();
        return all.Select(a => a.Select((x, i) => x / all.Max(o => o[i])).ToArray()).ToArray();
    }

    /// <summary>The same four of the plane: level flight at full throttle, the start as the player has it, its wheels on grass, and its weight.</summary>
    static float[] OfPlane(PlaneValues v)
    {
        var plane = new Airplane(v, new Level());
        float fastest = 30;
        while (plane.Steady(fastest + .5f, 0, 1).Climbs > 0 && fastest < 200) fastest += .5f;
        plane.Place(default, 0);
        var pilot = new EasyPilot();
        int steps = 0;
        for (; steps < 120 * 30 && plane.Latest.Velocity.Length() < 50 / 3.6f; steps++) plane.Next(pilot.Fly(plane, new(0, 0, 1, 0), plane.Below, (float)Car.Step));
        return [fastest * 3.6f, 1f / steps, v.Grip * v.BrakingGrass / v.Braking, v.Mass];
    }

    /// <summary>A road without an end.</summary>
    internal sealed class Level : IWorld
    {
        public System.Numerics.Vector2 PushOut(System.Numerics.Vector2 center, float radius) => default;
        public (float Height, Surface Surface) GroundAt(System.Numerics.Vector2 point) => (0, Surface.Road);
    }

    /// <summary>Opens it. The cards are there already, unless the window has another shape by now or a file was loaded again.</summary>
    public void Show(CarValues[] cars, Handling handling, int driven, Palette palette, Func<CarValues, Texture2D?> picture, Func<Texture2D?> plane)
    {
        _root.Visible = true;
        _clicked = false;
        if (_made is not { } m || !m.Cars.SequenceEqual(cars) || m.Handling != handling || m.Palette != palette || m.Room != _root.AbsoluteWidth) Make(cars, handling, palette, picture, plane);
        Choose(driven);
    }

    /// <summary>Makes the cards. It takes some ms for each car, so it is done while the city loads.</summary>
    internal void Make(CarValues[] cars, Handling handling, Palette palette, Func<CarValues, Texture2D?> picture, Func<Texture2D?> plane)
    {
        _made = (cars, handling, _palette = palette, _root.AbsoluteWidth);
        for (int i = _root.Children.Count - 1; i >= 0; i--) ((GraphicalUiElement)_root.Children[i]).Parent = null;
        _cards.Clear();
        int count = cars.Length + 1, across = Math.Min(count, Across), rows = (count + Across - 1) / Across;
        float beside = rows > Rows ? Between + Bar : 0, wide = Math.Min((_root.AbsoluteWidth - 2 * Edge - 28 - beside - Between * (across - 1)) / across, Widest);
        float whole = across * (wide + Between) - Between, view = Math.Min(rows, Rows) * (High + Between) - Between + (rows > Rows ? Next : 0);

        var all = new ContainerRuntime();                                       // takes the mouse, so that it is for nothing behind it
        (all.Width, all.Height) = (2 * Edge + whole + beside, view + 88);
        all.Anchor(Anchor.Center);
        _root.AddChild(all);
        Panel(all, Corner.Window, palette);
        Tab(all, 22, -22, Size.Row, palette).Text = "Choose a car";
        all.AddChild(_foot = Text(Size.Small, Chrome(_palette)));
        _foot.Anchor(Anchor.Bottom);
        _foot.Y = -20;
        SayKeys();

        _grid = Grid(whole + beside, view, rows > Rows);
        all.AddChild(_grid.Visual);
        var shares = Shares(cars, handling);
        for (int i = 0; i < cars.Length; i++) _cards.Add(Make(i, wide, cars[i].Name.Replace('_', ' '), shares[i], picture(cars[i])));
        _cards.Add(Make(cars.Length, wide, "Plane", shares[^1], plane()));
        Choose(Math.Min(Chosen, count - 1));
        _grid.ScrollChanged += (_, _) => Follow();
    }

    ScrollViewer Grid(float wide, float high, bool scrolls)
    {
        var grid = new ScrollViewer
        {
            X = Edge, Y = 36, Width = wide, Height = high, MouseWheelScrollSpeed = High + Between,
            VerticalScrollBarVisibility = scrolls ? ScrollBarVisibility.Visible : ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
        };
        var look = (ScrollViewerVisual)grid.Visual;
        look.Background.Visible = false;
        look.ClipContainerInstance.Dock(Dock.Fill);                             // to the very edge, without its border
        var cards = look.InnerPanelInstance;
        (cards.ChildrenLayout, cards.WrapsChildren, cards.StackSpacing) = (ChildrenLayout.LeftToRightStack, true, Between);
        var bar = (ScrollBarVisual)grid.VerticalScrollBar!.Visual;
        // the parts themselves: on a scroll bar Gum's TrackBackgroundColor and ScrollArrowColor change nothing once it is made
        bar.TrackInstance.Color = bar.UpButtonIcon.Color = bar.DownButtonIcon.Color = Ink;
        foreach (var part in new[] { bar.ThumbInstance, bar.UpButtonInstance!, bar.DownButtonInstance! }) part.BackgroundColor = Orange(_palette);
        return grid;
    }

    Card Make(int number, float wide, string called, float[] shares, Texture2D? picture)
    {
        var card = new ContainerRuntime { Width = wide, Height = High };
        // not RollOn, which also comes when the grid scrolls below a mouse that lies still. With the button down it drags the scroll bar
        card.RollOver += (_, e) => { if (number != Chosen && !((ICursor)((InputEventArgs)e).InputDevice!).PrimaryDown) Mark(number); };
        card.Click += (_, _) => { Mark(number); _clicked = true; };
        _grid.AddChild(card);
        var mark = Fill(card, 0, Corner.Card, Orange(_palette));
        var name = Text(Size.Line, Color.White, called);
        (name.X, name.Y) = (Inside + 2, 9);
        card.AddChild(name);
        SpriteRuntime? shown = null;
        if (picture != null)
        {
            var plate = Bare();
            (plate.X, plate.Y, plate.Width, plate.Height) = (Inside, Pictured, wide - 2 * Inside, CarPictures.High + 8);
            card.AddChild(plate);
            Fill(plate, 0, Corner.Picture, CarPictures.Back(_palette));
            float size = Math.Min((plate.Width - 8) / CarPictures.Wide, 1);
            shown = new SpriteRuntime { Texture = picture, WidthUnits = DimensionUnitType.Absolute, HeightUnits = DimensionUnitType.Absolute, Width = CarPictures.Wide * size, Height = CarPictures.High * size };
            plate.AddChild(shown);
            shown.Anchor(Anchor.Center);
        }
        var labels = new TextRuntime[Bars.Length];
        for (int i = 0; i < Bars.Length; i++)
        {
            float y = Lines + i * Line, x = Inside + 2 + Labels, room = wide - Inside - x;
            labels[i] = Text(Size.Small, Color.White, Bars[i]);
            (labels[i].X, labels[i].Y) = (Inside + 2, y);
            card.AddChild(labels[i]);
            card.AddChild(new RectangleRuntime { X = x, Y = y + 3, Width = room, Height = Thick, CornerRadius = Corner.Gauge, IsFilled = true, FillColor = Ink, StrokeWidth = 0 });
            card.AddChild(new RectangleRuntime { X = x + 3, Y = y + 6, Width = Math.Max((room - 6) * shares[i], 6), Height = Thick - 6, CornerRadius = Corner.GaugeInside, IsFilled = true, FillColor = Yellow(_palette), StrokeWidth = 0 });
        }
        return new(card, mark, name, labels, shown);
    }

    /// <summary>The gamepad was used last, so the words name its buttons.</summary>
    public bool Buttons
    {
        set
        {
            if (value == _buttons) return;
            _buttons = value;
            if (_made != null) SayKeys();
        }
    }
    void SayKeys() => _foot.Text = _buttons ? "D-pad: choose     A: drive it     B: close" : (_made!.Value.Cars.Length >= Across ? "W, A, S, D: choose" : "A, D: choose") + "     Click or Enter: drive it     G: close";
    internal string Foot => _foot.Text!;

    public void Close() => _root.Visible = false;

    /// <summary>The car was painted.</summary>
    public void Picture(int car, Texture2D? picture)
    {
        if (car < _cards.Count && _cards[car].Picture is { } shown) shown.Texture = picture;
    }

    /// <summary>Whether the car that is marked now shall be driven, also because of a click since the last time. right, down: what the pad says, 1 or -1.</summary>
    public bool Keys(KeyboardState keys, KeyboardState last, int right, int down, bool enter)
    {
        if (_clicked) return !(_clicked = false);
        int Pressed(params Key[] any) => any.Any(k => keys.IsKeyDown(k) && last.IsKeyUp(k)) ? 1 : 0;
        right = Math.Sign(right + Pressed(Key.D, Key.Right) - Pressed(Key.A, Key.Left));
        down = Math.Sign(down + Pressed(Key.S, Key.Down) - Pressed(Key.W, Key.Up));
        if (right != 0) Choose((Chosen + right + _cards.Count) % _cards.Count);
        if (down != 0) Choose(Below(Chosen, down, _cards.Count));
        return enter || Pressed(Key.Enter) > 0;
    }

    /// <summary>The car a row down or up (-1). Above a gap in the last row down goes to the last car, and at the top and the bottom it stays.</summary>
    static int Below(int car, int down, int count) => (car / Across + down) is var row && row >= 0 && row <= (count - 1) / Across ? Math.Min(car + down * Across, count - 1) : car;

    internal void Choose(int car)
    {
        Mark(car);
        _grid.ScrollIntoView(_cards[car].Box);
    }

    /// <summary>When the mouse scrolls: the chosen car goes along, to a row that is all in view.</summary>
    void Follow()
    {
        float from = (float)_grid.VerticalScrollBarValue, each = High + Between;
        int first = (int)MathF.Ceiling((from - 1) / each), last = (int)MathF.Floor((from + _grid.ClipContainer.AbsoluteHeight - High + 1) / each), row = Chosen / Across;
        int to = Math.Min(Chosen + (Math.Clamp(row, first, last) - row) * Across, _cards.Count - 1);
        if (to != Chosen) Mark(to);
    }

    /// <summary>For tests: the card of a car, the part of the grid that is in view and the middle of what drags it.</summary>
    internal (float Left, float Top, float Right, float Bottom) Place(int car) => Ends(_cards[car].Box);
    internal (float Left, float Top, float Right, float Bottom) View => Ends(_grid.ClipContainer);
    internal (float X, float Y)? Thumb => _grid.VerticalScrollBar is { IsVisible: true } bar && Ends(((ScrollBarVisual)bar.Visual).ThumbInstance) is var t ? ((t.Left + t.Right) / 2, (t.Top + t.Bottom) / 2) : null;
    static (float Left, float Top, float Right, float Bottom) Ends(GraphicalUiElement e) => (e.AbsoluteLeft, e.AbsoluteTop, e.AbsoluteRight, e.AbsoluteBottom);

    void Mark(int car)
    {
        Chosen = car;
        for (int i = 0; i < _cards.Count; i++)
        {
            bool on = i == car;
            _cards[i].Mark.FillColor = on ? Orange(_palette) : Blue(_palette);
            foreach (var t in _cards[i].Labels.Append(_cards[i].Name)) t.Color = on ? Ink : Color.White;
        }
    }
}
