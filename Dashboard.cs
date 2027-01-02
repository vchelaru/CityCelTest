using CarPhysics;
using Daylight;
using Gum;
using Gum.GueDeriving;
using Gum.Renderables;
using Gum.Wireframe;
using KernSmith.Gum;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using RenderingLibrary.Graphics;

namespace CityCelTest;

/// <summary>
/// Speedometer at the bottom right with a small tachometer, the gas and the gear beside it, a round map at the bottom left, clock at the top right. Drawn with Gum, in units of 1/720 of the
/// height of what it is drawn into, so it keeps its proportions in any window.
/// </summary>
public sealed class Dashboard
{
    const float Size = 188, Margin = 14, From = 225, Sweep = 270;           // degrees, counterclockwise from the right
    static readonly string[] GasNames = ["E", "", "F"];
    static readonly string[] PowerNames = ["0", "", "1"];
    static readonly string[] GearNames = Enumerable.Range(0, 20).Select(i => i == 0 ? "R" : i.ToString()).ToArray();

    static readonly string[] Times = Enumerable.Range(0, 1440).Select(i => $"{i / 60}:{i % 60:00}").ToArray();          // of every minute

    /// <summary>The time of day as text, in steps of so many minutes.</summary>
    public static string Clock(double hour, int step = 1) => Times[Minute(hour, step)];
    static int Minute(double hour, int step) => (int)(hour * 60 + .01) / step * step % 1440;

    Palette _palette = null!;
    /// <summary>The colors for the next Build.</summary>
    public Palette Palette { set => _palette = value; }
    readonly ContainerRuntime _root = new();
    /// <summary>What is on screen while driving. _keptLayer: only for its picture.</summary>
    public static readonly Layer Layer = new();
    static readonly Layer _keptLayer = new();
    /// <summary>What hardly ever changes: the faces of the dials and the key hints. Gum never draws it with the rest: it is drawn into a picture when it changes, before the scene (Keep), and the
    /// picture is shown in its place, see "Render Targets" in Gum's docs. The needles, the gear, the lamp, the map and the clock stay with Gum.</summary>
    readonly ContainerRuntime _kept = new();
    readonly List<ContainerRuntime> _faces = new();
    RenderTarget2D? _picture;
    (Point, float, float) _made;
    long _changed;                                                             // when it last had to be drawn again for another reason than its letters
    int _looks;
    int _letters;                                                              // which fonts the texts in it had when it was drawn
    readonly List<TextRuntime> _keptTexts = new();
    bool _showsKeys = true;
    bool _stale = true;
    Rectangle _hintsAt, _facesAt;
    readonly SpriteBatch _sprites;
    readonly List<GraphicalUiElement> _low = new();                             // the dials and the map
    KeyHints _planeKeys = null!;
    static readonly string[] DigitNames = Enumerable.Range(0, 10).Select(i => i.ToString()).ToArray();
    readonly TextRuntime[] _digits = new TextRuntime[4];                        // of the height, the thousands first
    int _shownHeight;
    bool _heightDial;                                                           // _rpm is the needle of the height
    /// <summary>m above the sea, for the dial of the plane, see HeightText.</summary>
    public float Height;
    bool _plane;
    /// <summary>The player is in the plane: the keys are those for flying.</summary>
    public bool Plane
    {
        set
        {
            if (_plane == value) return;
            (_plane, _stale) = (value, true);
            _planeKeys.All.Visible = value;
            _keys.All.Visible = !value && !_questKeys.All.Visible && !_eventKeys.All.Visible;
        }
    }
    KeyHints _keys = null!, _questKeys = null!, _eventKeys = null!;
    ContainerRuntime _dryKey = null!;
    bool _buttons;
    CircleRuntime _goal = null!;
    readonly SpriteRuntime[] _others = new SpriteRuntime[Online.Party.Players - 1];   // an arrow for each other player, in their color
    static readonly float MapMiddle = Margin + Size / 2, MapRadius = Size / 2 - 11;                      // the ring covers its edge
    readonly GraphicsDevice _device;
    readonly Texture2D _arrow, _white;
    readonly RouteLine _route;
    ContainerRuntime _north = null!;
    float _shownNorth;
    const float Low = .13f;                                                     // of a tank: from here on a lamp blinks
    ContainerRuntime _dry = null!;                                              // what to do without gas
    RectangleRuntime _lamp = null!;
    RectangleRuntime _speed = null!, _rpm = null!, _gas = null!;
    TextRuntime _lampText = null!, _gear = null!, _clock = null!;
    float _speedTop, _rpmTop;
    int _shownGear, _shownTime;
    Texture2D? _turn;                                                           // the arrow of a blinker
    readonly SpriteRuntime[] _turns = new SpriteRuntime[2];                     // left, right
    const float FarLine = 24;                                                   // the height of the line above the map that says how far it is to the destination
    TextRuntime _far = null!, _farInside = null!;
    readonly List<KeyHints> _columns = new();                                   // every column of hints that stands above the map: all of them make room for that line
    int _shownFar = -1;

    public Dashboard(Game game)
    {
        Panels.Start(game);
        KernSmithFontCreator.RegisterFont(Panels.Japanese, File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Content", "NotoSansJP-Bold.otf")), "Bold");
        _device = game.GraphicsDevice;
        _arrow = WorldMap.Arrow(_device);
        _white = WorldMap.Arrow(_device, Microsoft.Xna.Framework.Color.White);
        _route = new RouteLine(_device);
        _root.Dock(Dock.Fill);
        _root.HasEvents = false;
        Hud.Add(_root, Layer);
        _kept.Dock(Dock.Fill);
        _kept.HasEvents = false;
        Hud.Add(_kept, _keptLayer);
        _sprites = new SpriteBatch(_device);
    }

    /// <summary>Makes the dials for this car, so the needles always have room.</summary>
    /// <param name="plane">The dials of the plane: how high it is in place of the turns of the engine, and no gas.</param>
    public void Build(CarValues car, bool plane = false) { foreach (var _ in Steps(car, plane)) { } }
    (CarValues Car, bool Plane) _built;
    /// <summary>For the proposal: the same dials again, with another Corner.</summary>
    internal void Again() => Build(_built.Car, _built.Plane);

    /// <summary>The same in short steps, for the loading screen.</summary>
    public IEnumerable<object?> Steps(CarValues car, bool plane = false)
    {
        for (int i = _root.Children.Count - 1; i >= 0; i--) ((GraphicalUiElement)_root.Children[i]).Parent = null;
        for (int i = _kept.Children.Count - 1; i >= 0; i--) ((GraphicalUiElement)_kept.Children[i]).Parent = null;
        _low.Clear();
        _faces.Clear();
        _keptTexts.Clear();
        _stale = true;
        _built = (car, plane);
        _speedTop = plane ? 280 : MathF.Ceiling(car.TopSpeed * 1.08f / 20) * 20;
        _heightDial = plane;
        _rpmTop = plane ? 1 : MathF.Ceiling(car.Redline / 1000 + .4f) * 1000;
        _rpm = plane ? HeightDial(Margin + Size - 1, .6f) : Dial(Margin + Size - 1, .6f, _rpmTop / 1000, 2, 2, "rpm", (car.Redline / 1000, _rpmTop / 1000));
        yield return null;
        // on top of the other small one, so that all of them take no more of the width than before
        _gas = Dial(Margin + Size + 5, .5f, 1, .5f, 2, plane ? "power" : "gas", plane ? null : (.02f, Low), Margin + Size * .6f - 3, plane ? PowerNames : GasNames);
        yield return null;
        _speed = Dial(Margin, 1, _speedTop, _speedTop > 280 ? 60 : _speedTop > 160 ? 40 : _speedTop > 80 ? 20 : 10, 2, "km/h", null);
        yield return null;
        // an arrow for each blinker, in the corners above the speedometer that its disc leaves free
        _turn ??= WorldMap.Arrow(_device, new Color(70, 225, 95));
        var corners = new ContainerRuntime { Width = Size, Height = Size };
        corners.Anchor(Anchor.BottomRight);
        (corners.X, corners.Y) = (-Margin, -Margin);
        _root.AddChild(corners);
        _low.Add(corners);
        for (int i = 0; i < 2; i++)
            corners.AddChild(_turns[i] = new SpriteRuntime
            {
                Texture = _turn, WidthUnits = Gum.DataTypes.DimensionUnitType.Absolute, HeightUnits = Gum.DataTypes.DimensionUnitType.Absolute, Width = 30, Height = 30,
                XOrigin = HorizontalAlignment.Center, YOrigin = VerticalAlignment.Center, X = i == 0 ? 15 : Size - 15, Y = 15, Rotation = i == 0 ? 180 : 0, Visible = false,
            });

        var badge = new RectangleRuntime { Width = 42, Height = 48, CornerRadius = 8, IsFilled = true, FillColor = Color("yellow"), StrokeColor = Ink, StrokeWidth = 4 };
        badge.Anchor(Anchor.BottomRight);
        badge.X = -Margin - Size + 33;                                      // over the rims of both dials
        badge.Y = -Margin;
        _root.AddChild(badge);
        _low.Add(badge);
        badge.Visible = !plane;
        _gear = Text("1", 37, Ink);
        badge.AddChild(_gear);
        _gear.Anchor(Anchor.Center);
        _shownGear = 1;
        MapFrame();
        // as the words of the key hints, which move up by a line while it is there
        _far = Panels.Text(16, Microsoft.Xna.Framework.Color.White);
        _far.Anchor(Anchor.BottomLeft);
        (_far.XOrigin, _far.X, _far.Y, _far.OutlineThickness, _far.Visible) = (HorizontalAlignment.Center, MapMiddle, -Margin - Size - 5, 3, false);
        _root.AddChild(_far);
        _farInside = Panels.Text(16, Microsoft.Xna.Framework.Color.White);
        _farInside.X = 3;                                                   // an outline moves the letters to the right by its thickness
        _far.AddChild(_farInside);
        foreach (var column in _columns) column.All.Y = -HintsBottom;      // those that outlive this, such as the one of the free camera
        _shownFar = -1;
        yield return null;
        _columns.Remove(_keys);
        _columns.Remove(_questKeys);
        _columns.Remove(_eventKeys);
        _columns.Remove(_planeKeys);
        _kept.AddChild((_keys = Keys(KeyHints.Driving, KeyHints.DrivingButtons)).All);
        _story = false;
        _kept.AddChild((_questKeys = Keys(KeyHints.Quest, KeyHints.QuestButtons)).All);
        _questKeys.All.Visible = false;
        _kept.AddChild((_eventKeys = Keys(KeyHints.InEvent, KeyHints.InEventButtons)).All);
        _eventKeys.All.Visible = false;
        _kept.AddChild((_planeKeys = Keys(KeyHints.Plane, KeyHints.PlaneButtons)).All);
        _planeKeys.All.Visible = _plane = false;
        (_dry, _dryKey, _) = Panels.Prompt("F", Margin + 60, _palette, "Out of gas: fill up");
        _root.AddChild(_dry);                                               // above the hint of a circle
        NameDry();      // above the hint of a circle

        _corner = Corner;
        _shownMoney = -1;
        _shownGain = 0;
        if (_corner == 0)
        {
            var plate = new RectangleRuntime { Width = 116, Height = 50, CornerRadius = 9, IsFilled = true, FillColor = _palette["indigo"].Shade, StrokeColor = Ink, StrokeWidth = 4 };
            _plate = plate;
            plate.Anchor(Anchor.TopRight);
            (plate.X, plate.Y) = (-Margin, Margin);
            _root.AddChild(plate);
            var rim = new RectangleRuntime { Width = 108, Height = 42, CornerRadius = 6, IsFilled = false, StrokeColor = Color("chrome"), StrokeWidth = 4 };
            plate.AddChild(rim);
            rim.Anchor(Anchor.Center);
            _clock = Text(Times[_shownTime], 28, Microsoft.Xna.Framework.Color.White);
            plate.AddChild(_clock);
            _clock.Anchor(Anchor.Center);

            // the player's money below the clock, as wide as its number, and for a while what came in
            var purse = new RectangleRuntime { WidthUnits = Gum.DataTypes.DimensionUnitType.RelativeToChildren, Width = 24, Height = 38, CornerRadius = 9, IsFilled = true, FillColor = _palette["indigo"].Shade, StrokeColor = Ink, StrokeWidth = 4 };
            _purse = purse;
            purse.Anchor(Anchor.TopRight);
            (purse.X, purse.Y) = (-Margin, Margin + 56);
            _root.AddChild(purse);
            purse.AddChild(_money = Text("", 20, Microsoft.Xna.Framework.Color.White));
            _money.Anchor(Anchor.Center);
            _root.AddChild(_gain = Text("", 24, ShopPanel.Green));
            _gain.Anchor(Anchor.TopRight);
            (_gain.X, _gain.Y, _gain.OutlineThickness, _gain.Visible) = (-Margin - 6, Margin + 98, 2, false);
            yield break;
        }

        // the proposals: the rim of the dials, text 8 from it, everything right-aligned and laid out by Arrange
        ContainerRuntime Rimmed()
        {
            var box = Panels.Bare();
            box.Anchor(Anchor.TopRight);
            (box.X, box.Y) = (-Margin, Margin);
            _root.AddChild(box);
            Panels.Panel(box, 12, _palette);
            return box;
        }
        TextRuntime In(GraphicalUiElement box, int size, Color color, string text = "")
        {
            var t = Panels.Text(size, color, text);
            t.Anchor(Anchor.TopRight);
            box.AddChild(t);
            return t;
        }
        var white = Microsoft.Xna.Framework.Color.White;
        if (_corner == 2) _plate = Rimmed();
        var money = Rimmed();
        _purse = money;
        if (_corner == 4)
        {
            // the time where a car has it: in the speedometer, under the middle. It goes with the dials while somebody talks
            var at = Panels.Bare();
            (at.Width, at.Height) = (0, 0);
            at.Anchor(Anchor.BottomRight);
            (at.X, at.Y) = (-Margin - Size / 2, -Margin - Size / 2 + 45);
            _root.AddChild(at);
            _low.Add(at);
            _clock = Panels.Text(13, white, Times[_shownTime]);
            (_clock.XOrigin, _clock.YOrigin) = (HorizontalAlignment.Center, VerticalAlignment.Center);
            at.AddChild(_clock);
            _plate = _clock;
        }
        else
        {
            _clock = In(_corner == 2 ? _plate : money, _corner == 3 ? 21 : 27, _corner == 3 ? Color("chrome") : white, Times[_shownTime]);
            if (_corner != 2) _plate = _clock;
        }
        _money = In(money, 21, white);
        _gain = In(money, 21, ShopPanel.Green);
        _gain.Visible = false;
        _arrange = true;
    }

    /// <summary>For the proposal: which arrangement of the clock and the money the next Build makes. 0: as it was. 1: one plate, two lines. 2: two plates of one width. 3: one low plate, side by side. 4: the money alone, the time in the speedometer.</summary>
    public static int Corner;
    int _corner;
    bool _arrange;

    /// <summary>Sizes the plates of a proposal to their text.</summary>
    void Arrange()
    {
        _arrange = false;
        if (_corner == 0) return;
        const float pad = 19, up = 14, gap = 3, between = 18;
        bool clock = _plate.Visible, gain = _gain.Visible;
        float wc = _clock.GetAbsoluteWidth(), hc = _clock.GetAbsoluteHeight(), wm = _money.GetAbsoluteWidth(), hm = _money.GetAbsoluteHeight(), wg = gain ? _gain.GetAbsoluteWidth() : 0;
        float sums = Math.Max(wm, wg), y = up;
        switch (_corner)
        {
            case 1:
                if (clock) { (_clock.X, _clock.Y) = (-pad, y); y += hc + gap; }
                _purse.Width = Math.Max(sums, clock ? wc : 0) + 2 * pad;
                break;
            case 2:
                float wide = Math.Max(sums, wc) + 2 * pad;
                (_plate.Width, _plate.Height) = (wide, hc + 2 * up);
                (_clock.X, _clock.Y) = (-(wide - wc) / 2, up);
                (_purse.Width, _purse.Y) = (wide, clock ? Margin + hc + 2 * up + 6 : Margin);
                break;
            case 3:
                if (clock) (_clock.X, _clock.Y) = (-pad - sums - between, y);
                _purse.Width = sums + (clock ? wc + between : 0) + 2 * pad;
                break;
            default:
                _purse.Width = sums + 2 * pad;
                break;
        }
        float right = _corner == 2 ? (_purse.Width - sums) / 2 : pad;
        (_money.X, _money.Y) = (-right, y);
        y += hm;
        if (gain) { (_gain.X, _gain.Y) = (-right, y + gap); y += gap + hm; }
        _purse.Height = y + up;
    }

    GraphicalUiElement _purse = null!;
    TextRuntime _money = null!, _gain = null!;
    internal const double GainWaits = 1, GainCounts = 1;
    long _has, _shownMoney = -1, _coming, _shownGain;
    double _gainAt;
    /// <summary>What the player has.</summary>
    public long Money { set => _has = value; }
    /// <summary>So much came in, and the purse has it already: it shows under the money for a second, then goes over into it. 0: nothing shows.</summary>
    public void Gain(long yen) => (_coming, _gainAt) = (yen == 0 ? 0 : _shownGain + yen, -1);
    /// <summary>For tests: the money on the screen, and what came in while that shows.</summary>
    internal string MoneyShown => _money.Text + (_gain.Visible ? " " + _gain.Text : "");

    void ShowMoney(double now)
    {
        long left = 0;
        if (_coming > 0)
        {
            if (_gainAt < 0) _gainAt = now;
            double counted = (now - _gainAt - GainWaits) / GainCounts;
            left = counted >= 1 ? 0 : (long)Math.Ceiling(_coming * (1 - Math.Max(counted, 0)));
            if (left == 0) _coming = 0;
        }
        long shows = _has - left;
        if (shows == _shownMoney && left == _shownGain) return;
        _money.Text = ShopPanel.Yen(_shownMoney = shows);
        if (left > 0) _gain.Text = "+" + ShopPanel.Yen(left);
        if (_gain.Visible != left > 0) _gain.Visible = left > 0;
        (_shownGain, _arrange) = (left, true);
    }

    /// <summary>A column of keys at its place above the map.</summary>
    internal KeyHints Keys((string Key, string Text)[] keys, (string Key, string Text)[] buttons)
    {
        var column = new KeyHints(Margin + 6, HintsBottom, _palette, keys, buttons);
        _columns.Add(column);
        return column;
    }

    /// <summary>Where the lowest hint of any column ends, from the bottom: above the map, and above the line that says how far it is while that is there.</summary>
    float HintsBottom => Margin + Size + 10 + (_far.Visible ? FarLine : 0);

    /// <summary>The gamepad was used last, so the hints name its buttons.</summary>
    public bool Buttons
    {
        set
        {
            _keys.Buttons = _planeKeys.Buttons = _questKeys.Buttons = _eventKeys.Buttons = value;
            if (value == _buttons) return;
            (_buttons, _stale) = (value, true);
            NameDry();
        }
    }
    /// <summary>The gamepad in use, for the names of its buttons.</summary>
    public PadKind Pad
    {
        set
        {
            if (value == _pad) return;
            (_pad, _stale) = (value, true);
            _keys.Kind = _planeKeys.Kind = _questKeys.Kind = _eventKeys.Kind = value;
        }
    }
    PadKind _pad;
    KeyHints Shows => _plane ? _planeKeys : _questKeys.All.Visible ? _questKeys : _eventKeys.All.Visible ? _eventKeys : _keys;
    /// <summary>The own car is in an event: the hints leave out what is off until it is over.</summary>
    public bool Event
    {
        set
        {
            if (_eventKeys.All.Visible == value) return;
            (_eventKeys.All.Visible, _keys.All.Visible, _stale) = (value, !value, true);
        }
    }
    /// <summary>A quest plays: the hints are only those for driving, and while it shows something the clock is away.</summary>
    public (bool Plays, bool Stages) Quest
    {
        set
        {
            if (_plate.Visible == value.Stages) (_plate.Visible, _arrange) = (!value.Stages, true);
            bool money = !value.Stages || _gain.Visible;
            if (_purse.Visible != money) _purse.Visible = money;
            if (_questKeys.All.Visible == value.Plays) return;
            (_questKeys.All.Visible, _keys.All.Visible, _stale) = (value.Plays, !value.Plays, true);
        }
    }
    bool _story;
    /// <summary>Story Mode: F only fills the tank, as a repair is paid there, and no key brings another car or puts it back at the start.</summary>
    public bool Story
    {
        set
        {
            if (value == _story) return;
            foreach (var column in _columns)
            {
                column.Say(value ? KeyHints.Repairs : KeyHints.Fills, value ? KeyHints.Fills : KeyHints.Repairs);
                column.Show(KeyHints.Car, !value);
                column.Show(KeyHints.Restart, !value);
            }
            (_story, _stale) = (value, true);
        }
    }
    GraphicalUiElement _plate = null!;                                            // of the clock
    internal string DryKey => _dryKey.Children.OfType<TextRuntime>().First().Text!;
    void NameDry() => Panels.Name(_dryKey, _buttons ? "D-pad down" : "F");

    static readonly Color Ink = new(26, 28, 44);
    Color Color(string name) => _palette[name].Mid;

    static TextRuntime Text(string text, int size, Color color) => new()
    {
        Font = "Arial", IsBold = true, FontSize = size, Color = color, Text = text,
        WidthUnits = Gum.DataTypes.DimensionUnitType.RelativeToChildren, HeightUnits = Gum.DataTypes.DimensionUnitType.RelativeToChildren, Width = 0, Height = 0,
    };

    /// <summary>The rim of the map, the car on it and the north.</summary>
    void MapFrame()
    {
        var frame = new ContainerRuntime { Width = Size, Height = Size };
        frame.Anchor(Anchor.BottomLeft);
        (frame.X, frame.Y) = (Margin, -Margin);
        _root.AddChild(frame);
        _low.Add(frame);
        Ring(Size / 2, 5, Ink);
        Ring(Size / 2 - 4, 7, Color("chrome"));
        Ring(Size / 2 - 10, 3, Ink);
        _goal = new CircleRuntime { Width = 18, Height = 18, XOrigin = HorizontalAlignment.Center, YOrigin = VerticalAlignment.Center, IsFilled = true, FillColor = Color("orange"), StrokeColor = Ink, StrokeWidth = 3, Visible = false };
        frame.AddChild(new SpriteRuntime
        {
            Texture = _arrow, WidthUnits = Gum.DataTypes.DimensionUnitType.Absolute, HeightUnits = Gum.DataTypes.DimensionUnitType.Absolute, Width = 34, Height = 34,
            XOrigin = HorizontalAlignment.Center, YOrigin = VerticalAlignment.Center, X = Size / 2, Y = Size / 2 + MiniMapView.Low * MapRadius, Rotation = 90,
        });
        _north = new ContainerRuntime { Width = 26, Height = 26, XOrigin = HorizontalAlignment.Center, YOrigin = VerticalAlignment.Center };
        frame.AddChild(_north);
        _north.AddChild(new CircleRuntime { Width = 26, Height = 26, IsFilled = true, FillColor = Color("chrome"), StrokeColor = Ink, StrokeWidth = 2.5f });
        var n = Text("N", 15, Color("red"));
        _north.AddChild(n);
        n.Anchor(Anchor.Center);
        North(_shownNorth);
        for (int i = 0; i < _others.Length; i++)
            frame.AddChild(_others[i] = new SpriteRuntime
            {
                Texture = _white, WidthUnits = Gum.DataTypes.DimensionUnitType.Absolute, HeightUnits = Gum.DataTypes.DimensionUnitType.Absolute, Width = 28, Height = 28,
                XOrigin = HorizontalAlignment.Center, YOrigin = VerticalAlignment.Center, Visible = false,
            });
        frame.AddChild(_goal);                                              // over the N, when it lies in the north

        void Ring(float r, float width, Color color) => frame.AddChild(new CircleRuntime { X = Size / 2 - r, Y = Size / 2 - r, Width = r * 2, Height = r * 2, IsFilled = false, StrokeColor = color, StrokeWidth = width });
    }

    void North(float heading)
    {
        var at = MiniMapView.North(_shownNorth = heading) * (Size / 2 - 13);
        (_north.X, _north.Y) = (Size / 2 + at.X, Size / 2 + at.Y);
    }

    /// <summary>A round dial from 0 to top with a number every step, at the bottom, this far from the right. scale: 1 is as large as the map. names: instead of the numbers. Returns its needle.</summary>
    RectangleRuntime Dial(float right, float scale, float top, float step, int parts, string unit, (float From, float To)? red, float bottom = Margin, string[]? names = null)
    {
        var (dial, face, middle, thin) = Plate(right, scale, bottom);
        var on = face;
        if (red is var (from, to))
        {
            float a = Angle(from, top), b = Angle(to, top), r = middle - 17 * thin;
            face.AddChild(new ArcRuntime { X = middle - r, Y = middle - r, Width = r * 2, Height = r * 2, StartAngle = b, SweepAngle = a - b, Thickness = 9 * scale, Color = Color("red") });
        }
        int ticks = (int)MathF.Round(top / step * parts);
        var numbers = new List<TextRuntime>();                             // after all ticks: Gum draws in this order, and each change between shapes and text costs a draw
        for (int i = 0; i <= ticks; i++)
        {
            bool major = i % parts == 0;
            float value = i * step / parts, a = Angle(value, top), length = (major ? 13 : 7) * scale;
            string? name = major ? names?[i / parts] : null;                 // it stands in place of its tick
            if (name is null or "")
            {
                var tick = Bar(length, (major ? 4 : 2.5f) * thin, Microsoft.Xna.Framework.Color.White, 0);
                (tick.X, tick.Y) = At(a, middle - 17 * thin - length);
                tick.Rotation = a;
            }
            if (!major) continue;
            var number = Text(name ?? ((int)MathF.Round(value)).ToString(), scale < 1 ? 13 : 17, Microsoft.Xna.Framework.Color.White);
            (number.XOrigin, number.YOrigin) = (HorizontalAlignment.Center, VerticalAlignment.Center);
            (number.X, number.Y) = At(a, name == null ? middle - 43 * scale : middle - 25 * thin);
            numbers.Add(number);
        }
        if (names != null)
        {
            _lamp = new RectangleRuntime { Width = 34, Height = 17, CornerRadius = 5, IsFilled = true, FillColor = Color("red"), StrokeWidth = 0, XOrigin = HorizontalAlignment.Center, YOrigin = VerticalAlignment.Center, X = middle, Y = middle + 62 * scale, Visible = false };
            dial.AddChild(_lamp);
        }
        foreach (var number in numbers) face.AddChild(number);
        var label = Text(unit, scale < 1 ? 11 : 14, Color("yellow"));
        (label.XOrigin, label.YOrigin, label.X, label.Y) = (HorizontalAlignment.Center, VerticalAlignment.Center, middle, middle + 62 * scale);
        (names == null ? face : dial).AddChild(label);                     // on the lamp it changes its color
        if (names != null) _lampText = label;
        on = dial;

        // ends just inside the numbers, so it never hides the one it points at
        var needle = Bar(42 * scale, 8.5f * Math.Max(scale, .6f), Color("orange"), 4 * scale);
        (needle.X, needle.Y) = (middle, middle);
        (needle.StrokeColor, needle.StrokeWidth) = (Ink, 1.5f * scale);
        Disc(12 * scale, Ink);
        Disc(8 * scale, Color("chrome"));
        return needle;

        (float X, float Y) At(float degrees, float r) => (middle + MathF.Cos(MathHelper.ToRadians(degrees)) * r, middle - MathF.Sin(MathHelper.ToRadians(degrees)) * r);
        void Disc(float r, Color color) => Dashboard.Disc(on, middle, r, color);
        RectangleRuntime Bar(float length, float width, Color color, float round) => Dashboard.Bar(on, length, width, color, round);
    }

    /// <summary>The empty disc of a dial with its rim. Dial: what moves. Face: what stands still, at the same place. Thin: rims and numbers shrink less than the dial.</summary>
    (ContainerRuntime Dial, ContainerRuntime Face, float Middle, float Thin) Plate(float right, float scale, float bottom)
    {
        float size = Size * scale, middle = size / 2, thin = Math.Max(scale, .75f);
        var (dial, face) = (Box(), Box());
        _root.AddChild(dial);
        _low.Add(dial);
        _kept.AddChild(face);
        _faces.Add(face);
        Disc(face, middle, middle, Ink);
        Disc(face, middle, middle - 4 * thin, Color("chrome"));
        Disc(face, middle, middle - 10 * thin, Ink);
        Disc(face, middle, middle - 13 * thin, _palette["indigo"].Shade);
        return (dial, face, middle, thin);

        ContainerRuntime Box()
        {
            var box = new ContainerRuntime { Width = size, Height = size };
            box.Anchor(Anchor.BottomRight);
            (box.X, box.Y) = (-right, -bottom);
            return box;
        }
    }

    static void Disc(ContainerRuntime on, float middle, float r, Color color) => on.AddChild(new CircleRuntime { X = middle - r, Y = middle - r, Width = r * 2, Height = r * 2, IsFilled = true, FillColor = color, StrokeWidth = 0 });

    /// <summary>It turns around the middle of its left end.</summary>
    static RectangleRuntime Bar(ContainerRuntime on, float length, float width, Color color, float round)
    {
        var bar = new RectangleRuntime { Width = length, Height = width, XOrigin = HorizontalAlignment.Left, YOrigin = VerticalAlignment.Center, IsFilled = true, FillColor = color, StrokeWidth = 0, CornerRadius = round };
        on.AddChild(bar);
        return bar;
    }

    /// <summary>The height of the plane: a needle that goes around once in 500 m, and a window with four digits over it, so that it never hides them. Returns the needle.</summary>
    RectangleRuntime HeightDial(float right, float scale)
    {
        var (dial, face, middle, thin) = Plate(right, scale, Margin);
        const int parts = 5;                                                // ticks for every number
        int ticks = (int)(HeightText.Around / 100) * parts;
        var numbers = new List<TextRuntime>();                              // after all ticks, as in Dial
        for (int i = 0; i < ticks; i++)
        {
            bool major = i % parts == 0;
            float a = 90 - 360f * i / ticks, length = major ? 5 : 3;
            var tick = Bar(face, length, (major ? 4 : 2) * thin, Microsoft.Xna.Framework.Color.White, 0);
            (tick.X, tick.Y) = At(a, middle - 17 * thin - length);
            tick.Rotation = a;
            if (major) numbers.Add(Centered(DigitNames[i / parts], 13, Microsoft.Xna.Framework.Color.White, At(a, 32.3f)));
        }
        foreach (var number in numbers) face.AddChild(number);
        face.AddChild(Centered("x 100 m", 9, Color("yellow"), (middle, middle - 16.5f)));

        // to the ticks, so that its end shows beside the window of the digits
        var needle = Bar(dial, 40, 8.5f * scale, Color("orange"), 4 * scale);
        (needle.X, needle.Y) = (middle, middle);
        (needle.StrokeColor, needle.StrokeWidth) = (Ink, 1.5f * scale);
        const float wide = 7.6f, high = 12.5f, rim = 1.3f;                  // of one digit
        float left = middle - 2 * wide, top = middle + 15 - high / 2;
        Box(left - rim, top - rim, 4 * wide + 2 * rim, high + 2 * rim, 2, Color("chrome"));
        for (int i = 0; i < 4; i++) Box(left + i * wide + .25f, top, wide - .5f, high, 0, Ink);
        Disc(dial, middle, 12 * scale, Ink);
        Disc(dial, middle, 8 * scale, Color("chrome"));
        for (int i = 0; i < 4; i++) dial.AddChild(_digits[i] = Centered("0", 13, Microsoft.Xna.Framework.Color.White, (left + (i + .5f) * wide, top + high / 2)));
        _shownHeight = 0;
        return needle;

        (float X, float Y) At(float degrees, float r) => (middle + MathF.Cos(MathHelper.ToRadians(degrees)) * r, middle - MathF.Sin(MathHelper.ToRadians(degrees)) * r);
        void Box(float x, float y, float width, float height, float round, Color color) => dial.AddChild(new RectangleRuntime { X = x, Y = y, Width = width, Height = height, IsFilled = true, FillColor = color, StrokeWidth = 0, CornerRadius = round });
        static TextRuntime Centered(string text, int size, Color color, (float X, float Y) at)
        {
            var t = Text(text, size, color);
            (t.XOrigin, t.YOrigin, t.X, t.Y) = (HorizontalAlignment.Center, VerticalAlignment.Center, at.X, at.Y);
            return t;
        }
    }

    /// <summary>The needle and the digits of the height. A text is set only when its digit changes.</summary>
    void ShowHeight()
    {
        _rpm.Rotation = 90 - HeightText.Needle(Height);
        int now = HeightText.Shown(Height);
        if (now == _shownHeight) return;
        for (int i = 0; i < 4; i++)
            if (HeightText.Digit(now, i) is var digit && digit != HeightText.Digit(_shownHeight, i)) _digits[i].Text = DigitNames[digit];
        _shownHeight = now;
    }

    /// <summary>For tests: the digits of the height as they are on the screen, and the meters since the needle last passed the 0.</summary>
    internal string HeightShown => !_heightDial ? "none" : FormattableString.Invariant($"{string.Concat(_digits.Select(d => d.Text))}, needle {MathF.Floor((90 - _rpm.Rotation) / 360 * HeightText.Around):F0}");

    /// <summary>For tests: the column with the keys is on screen.</summary>
    internal bool ShowsKeys => _showsKeys;
    internal string Hints => ShowHints ? Shows.Seen : "";
    /// <summary>The columns of keys are wanted at all: not for a picture. What asks the player to do something at this moment stays.</summary>
    public bool ShowHints { get; set; } = true;

    /// <summary>For tests: where the needle of the gas points, 0 to 1, and what else shows.</summary>
    internal string GasShown => FormattableString.Invariant($"{(From - _gas.Rotation) / Sweep:F2}{(_lamp.Visible ? " lamp" : "")}{(_dry.Visible ? " message" : "")}");

    /// <summary>For tests: what the line above the map says of the way to the destination, or "none" without one.</summary>
    internal string FarShown => _far.Visible ? _farInside.Text! : "none";
    /// <summary>For tests: whether the lowest hint of the column in view ends above that line, from their boxes.</summary>
    internal string FarRoom => !_far.Visible ? "no distance" : Shows.All.AbsoluteBottom <= _far.AbsoluteTop ? "below the hints" : $"over the hints by {Shows.All.AbsoluteBottom - _far.AbsoluteTop:0}";

    /// <summary>For tests: how far the arrow of each other player on the map is turned, in degrees against the clock from pointing right.</summary>
    internal string OthersShown => string.Join(' ', _others.Where(o => o.Visible).Select(o => FormattableString.Invariant($"{(o.Rotation % 360 + 360) % 360:0}")));

    /// <summary>For tests: the arrow of a blinker that is lit at this moment.</summary>
    internal string SignalShown => _turns[0].Visible ? "left" : _turns[1].Visible ? "right" : "none";

    static float Angle(float value, float top) => From - Sweep * Math.Clamp(value / top, 0, 1);

    /// <summary>What the needles point at, read back from their angles. In the plane its height in place of the rpm, which its needle alone doesn't tell.</summary>
    public string Shown => $"{(From - _speed.Rotation) / Sweep * _speedTop:F1} km/h {(_heightDial ? $"{Height:F0} m" : $"{(From - _rpm.Rotation) / Sweep * _rpmTop:F0} rpm")} {_gear.Text}";

    /// <summary>At the beginning of a frame, before anything is drawn: draws what stands still into its picture again, if it changed or the size did. size: of the picture that it will be shown in.</summary>
    public void Keep(Point size)
    {
        // Gum follows a new size of the window a little later than the back buffer does, so its own numbers count too
        var made = (size, GraphicalUiElement.CanvasWidth, GraphicalUiElement.CanvasHeight);
        if (_faces.Count == 0) return;
        // Gum makes sharper letters for a new size of the window a quarter of a second after it stopped changing, and only for texts that it is shown. So for two seconds after a change,
        // and three frames at least, it looks at these in every frame, and the picture is drawn again when their letters are others. All the time, that would take 0.2 ms a frame
        if (_stale || made != _made) (_changed, _looks) = (System.Diagnostics.Stopwatch.GetTimestamp(), 3);
        bool looks = _looks > 0 || System.Diagnostics.Stopwatch.GetElapsedTime(_changed).TotalSeconds < 2;
        if (looks)
        {
            _looks = Math.Max(_looks - 1, 0);
            Hud.Prepare(_keptLayer, size);
        }
        if (!_stale && made == _made && (!looks || Letters() == _letters)) return;
        string why = _stale ? "new" : made != _made ? "size" : "letters";
        _made = made;
        if (_picture == null || _picture.Width != size.X || _picture.Height != size.Y)
        {
            _picture?.Dispose();
            _picture = new RenderTarget2D(_device, size.X, size.Y, false, SurfaceFormat.Color, DepthFormat.None);
        }
        var renderer = GumService.Default.SystemManagers.Renderer;
        _device.SetRenderTarget(_picture);
        _device.Clear(Microsoft.Xna.Framework.Color.Transparent);
        renderer.IsDrawingToTransparentTarget = true;                       // so that what lies over each other adds up, and the picture is laid over the scene with AlphaBlend
        Hud.Draw(_keptLayer, size);
        renderer.IsDrawingToTransparentTarget = false;
        _device.SetRenderTarget(null);
        _letters = Letters();
        // in pixels, with room for what is drawn beyond a box: the rims of the caps and the outlines of the words
        float unit = size.Y / 720f;
        Rectangle Around(IEnumerable<GraphicalUiElement> all)
        {
            float left = all.Min(e => e.AbsoluteLeft) - 8, top = all.Min(e => e.AbsoluteTop) - 8, right = all.Max(e => e.AbsoluteRight) + 8, bottom = all.Max(e => e.AbsoluteBottom) + 8;
            return Rectangle.Intersect(new((int)MathF.Floor(left * unit), (int)MathF.Floor(top * unit), (int)MathF.Ceiling((right - left) * unit) + 1, (int)MathF.Ceiling((bottom - top) * unit) + 1), new(0, 0, size.X, size.Y));
        }
        (_hintsAt, _facesAt, _stale) = (Around([Shows.All]), Around(_faces), false);
        // the middle of each dial, where its disc lets nothing through, so that a picture that came out wrong is in the recording. Three pixels, only when it was drawn again
        var middles = new Color[_faces.Count];
        for (int i = 0; i < middles.Length; i++)
        {
            var f = _faces[i];
            var at = new Rectangle(Math.Clamp((int)((f.AbsoluteLeft + f.AbsoluteRight) / 2 * unit), 0, size.X - 1), Math.Clamp((int)((f.AbsoluteTop + f.AbsoluteBottom) / 2 * unit), 0, size.Y - 1), 1, 1);
            _picture.GetData(0, at, middles, i, 1);
        }
        Notes?.Invoke(Drawn = DrawnNote(why, size, middles, Versions()));
    }

    /// <summary>For the recording: a line each time the picture of the dials was drawn again.</summary>
    public Action<string>? Notes;
    /// <summary>For tests: the last of them.</summary>
    internal string? Drawn { get; private set; }

    /// <summary>middles: the color in the middle of each dial, which its disc covers. versions: of the shader for shapes that have drawn so far.</summary>
    internal static string DrawnNote(string why, Point size, Color[] middles, string versions) =>
        $"dials why={why} picture={size.X}x{size.Y} middles={string.Join(',', middles.Select(m => $"{m.R:x2}{m.G:x2}{m.B:x2}{m.A:x2}"))} shapes={versions}{(middles.Any(m => m.A < 255) ? " broken=yes" : "")}";

    /// <summary>Apos.Shapes draws a batch with one of several versions of its shader, by what the batches before it needed: the numbers of those that have drawn, each the sum of its
    /// ShapeFeatures. It keeps them to itself, so this looks into it, and says ? when it can't.</summary>
    static string Versions()
    {
        var batch = global::Gum.Renderables.ShapeRenderer.Self.ShapeBatch;
        return batch.GetType().GetField("_compiled", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(batch) is bool[] drew
            ? string.Join('+', Enumerable.Range(0, drew.Length).Where(i => drew[i])) + $"/{(int)batch.UsedFeatures}" : "?";
    }

    int Letters()
    {
        if (_keptTexts.Count == 0) Find(_kept);
        var all = new HashCode();
        foreach (var t in _keptTexts) all.Add(System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(t.BitmapFont));
        return all.ToHashCode();

        void Find(GraphicalUiElement e)
        {
            if (e is TextRuntime t) _keptTexts.Add(t);
            foreach (var c in e.Children) if (c is GraphicalUiElement g) Find(g);
        }
    }

    /// <summary>For tests: which parts of the picture the last frame showed.</summary>
    internal (bool Hints, bool Faces) KeptShown { get; private set; }

    /// <summary>The picture of what stands still. live: for tests, Gum draws it now instead, as it would without the picture.</summary>
    internal void ShowKept(bool hints, bool faces, bool live = false)
    {
        if (live)
        {
            Hud.Draw(_keptLayer, new(_device.Viewport.Width, _device.Viewport.Height));
            return;
        }
        KeptShown = (hints && _picture != null && !_stale, faces && _picture != null && !_stale);
        if (_picture == null || _stale) return;
        _sprites.Begin(SpriteSortMode.Deferred, Microsoft.Xna.Framework.Graphics.BlendState.AlphaBlend, SamplerState.PointClamp);
        if (hints) _sprites.Draw(_picture, _hintsAt, _hintsAt, Microsoft.Xna.Framework.Color.White);
        if (faces) _sprites.Draw(_picture, _facesAt, _facesAt, Microsoft.Xna.Framework.Color.White);
        _sprites.End();
    }

    /// <summary>step: minutes from one time on the clock to the next. look: the colors of this moment. goal: a place to mark on the map, on its rim when it is
    /// further away. route: the way there. talking: a talk covers the dials and the map. keys: they do now what the column says. gas: 0 to 1, a full tank. signal: the side of the blinker that is lit now, 1 left and -1 right.</summary>
    public void Draw(GameTime time, in CarState car, double hour, int step, MiniMap map, Look look, System.Numerics.Vector2? goal = null, Traffic.Route? route = null, bool talking = false, bool keys = true, IReadOnlyList<OnMap>? others = null, float gas = 1, int signal = 0)
    {
        var window = _device.Viewport;
        float unit = window.Height / 720f;
        // darker with the shade, and with a little of its color
        var shade = System.Numerics.Vector3.Min(Look.Apply(look.Shadow, System.Numerics.Vector3.One), System.Numerics.Vector3.One);
        float bright = shade.X * .299f + shade.Y * .587f + shade.Z * .114f;
        shade = System.Numerics.Vector3.Lerp(new(bright), shade, .4f) * (.7f + .3f * bright);
        if (_low[0].Visible == talking) foreach (var part in _low) part.Visible = !talking;
        _showsKeys = keys && ShowHints;
        if (_goal.Visible != goal.HasValue) _goal.Visible = goal.HasValue;
        if (goal is { } g)
        {
            var at = map.ToDial(car, g);
            at *= Math.Min(1, .93f / Math.Max(at.Length(), .01f)) * MapRadius;
            (_goal.X, _goal.Y) = (Size / 2 + at.X, Size / 2 + at.Y);
        }
        // how far it still is: along the line, and straight where there is none
        bool far = goal.HasValue && !talking;
        if (_far.Visible != far)
        {
            // the key hints stand above it: their picture is drawn again once
            (_far.Visible, _stale) = (far, true);
            foreach (var column in _columns) column.All.Y = -HintsBottom;
        }
        if (goal is { } to && DistanceText.Shown(route is { Leads: true } && route.Goal == to ? System.Numerics.Vector2.Distance(car.InWorld, route.Start) + route.Left : System.Numerics.Vector2.Distance(to, car.InWorld)) is var meters && meters != _shownFar)
            _far.Text = _farInside.Text = DistanceText.Of(_shownFar = meters);
        for (int i = 0; i < _others.Length; i++)
        {
            bool there = i < (others?.Count ?? 0);
            if (_others[i].Visible != there) _others[i].Visible = there;
            if (!there) continue;
            var at = map.ToDial(car, others![i].Place);
            at *= Math.Min(1, .93f / Math.Max(at.Length(), .01f)) * MapRadius;
            (_others[i].X, _others[i].Y, _others[i].Color, _others[i].Rotation) = (Size / 2 + at.X, Size / 2 + at.Y, others[i].Color, map.Turn(car, others[i].Heading));
        }
        ShowKept(keys && ShowHints, !talking);
        if (!talking)
        {
            var middle = new Vector2(MapMiddle * unit, window.Height - MapMiddle * unit);
            map.Draw(car, middle, MapRadius * unit, new Color(System.Numerics.Vector3.Max(shade, new(.50f, .54f, .80f))));      // never too dark to read
            if (route != null) _route.Draw(route, map, car, middle, MapRadius * unit, 9 * unit);
        }
        if (car.Heading != _shownNorth) North(car.Heading);
        _speed.Rotation = Angle(MathF.Abs(car.Speed) * 3.6f, _speedTop);
        if (_heightDial) ShowHeight();
        else _rpm.Rotation = Angle(car.Rpm, _rpmTop);
        _gas.Rotation = Angle(gas, 1);
        bool lit = !_plane && (gas <= 0 || gas < Low && time.TotalGameTime.TotalSeconds % 1 < .6);
        if (_lamp.Visible != lit) (_lamp.Visible, _lampText.Color) = (lit, lit ? Microsoft.Xna.Framework.Color.White : Color("yellow"));
        for (int i = 0; i < 2; i++) if (_turns[i].Visible != (signal == 1 - 2 * i)) _turns[i].Visible = signal == 1 - 2 * i;
        bool dry = !_plane && gas <= 0 && keys;
        if (_dry.Visible != dry) _dry.Visible = dry;
        if (car.Gear != _shownGear) _gear.Text = GearNames[Math.Max(_shownGear = car.Gear, 0)];
        ShowMoney(time.TotalGameTime.TotalSeconds);
        int now = Minute(hour, step);
        if (now != _shownTime) (_clock.Text, _arrange) = (Times[_shownTime = now], true);
        if (_arrange) Arrange();
        Hud.Draw(Layer, new(window.Width, window.Height));
    }
}
