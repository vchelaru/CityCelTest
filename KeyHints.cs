using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using static CityCelTest.Panels;

namespace CityCelTest;

/// <summary>The keys that a player needs and what they do, in a column above the round map, or the buttons of the gamepad when that was used last. Without a plate: an outline keeps the words readable on any street.</summary>
sealed class KeyHints
{
    const string Menu = "Menu, play together";
    const string Hide = "Hide these hints";
    /// <summary>What F does, and in Story Mode, where a repair costs money.</summary>
    public const string Repairs = "Repair, fill up", Fills = "Fill up";

    /// <summary>What G does, and the plane is among them. Not in Story Mode.</summary>
    public const string Car = "Car";

    /// <summary>What R does. Not in Story Mode.</summary>
    public const string Restart = "Restart";

    /// <summary>What Space does while it is held: the hand brake.</summary>
    public const string Drift = "Drift";

    public static readonly (string Key, string Text)[] Driving =
    [
        ("M", "Map"),
        ("J", "Quests"),
        ("G", Car),
        ("F", Repairs),
        ("Space", Drift),
        ("Q E", "Turn signals"),
        ("R", Restart),
        ("T", "Time"),
        ("C", "Camera"),
        ("Arrow + Home End", "Look up, down"),
        ("V", "Haze"),
        ("K", "Clouds, rain, hail"),
        (HintsShown.Key, Hide),
        .. OperatingSystem.IsBrowser() ? Array.Empty<(string, string)>() : [("P", "Place for a quest")],       // it writes a file
        ("Esc", Menu),
    ];

    /// <summary>At the beginning of a drive of a quest: only how to drive.</summary>
    public static readonly (string Key, string Text)[] Quest = { ("W", "Gas"), ("S", "Brake"), ("A D", "Steer") };
    public static readonly (string Key, string Text)[] QuestButtons = { ("RT", "Gas"), ("LT", "Brake"), ("Left stick", "Steer") };

    /// <summary>In the plane, see CityPlane.cs.</summary>
    public static readonly (string Key, string Text)[] Plane =
    [
        ("Arrow up", "Engine: full"),
        ("Arrow down", "Engine: low, off. Brake"),
        ("S", "Nose up, brake"),
        ("W", "Nose down"),
        ("A D", "Turn"),
        ("Arrow left right", "Look"),
        ("G", Car),
        ("M", "Map"),
        ("R", Restart),
        ("T", "Time"),
        ("C", "Camera"),
        ("V", "Haze"),
        ("K", "Clouds, rain, hail"),
        (HintsShown.Key, Hide),
        ("Esc", Menu),
    ];
    public static readonly (string Key, string Text)[] PlaneButtons =
    [
        ("RT", "Gas"),
        ("LT", "Less gas, brake"),
        ("Left stick", "Turn, pull to climb"),
        ("Right stick", "Look"),
        ("X", Car),
        ("Back", "Map"),
        ("Y", "Camera"),
        (HintsShown.Button, Hide),
        ("Start", Menu),
    ];

    /// <summary>With the free camera: how it flies, and which of the other keys work then too.</summary>
    public static readonly (string Key, string Text)[] Flying =
    {
        ("W A S D", "Move"),
        ("Arrow keys", "Look"),
        ("Right mouse button", "Hold to look"),
        ("Q", "Down"),
        ("E", "Up"),
        ("Shift", "Faster"),
        ("C", "Back to the car"),
        ("M", "Map"),
        ("G", Car),
        ("F", Repairs),
        ("R", Restart),
        ("T", "Time"),
        ("V", "Haze"),
        ("K", "Clouds, rain, hail"),
        (HintsShown.Key, Hide),
        ("Esc", Menu),
    };

    /// <summary>What is only for testing needs a key alone, so it isn't here.</summary>
    public static readonly (string Key, string Text)[] DrivingButtons =
    {
        ("Back", "Map"),
        ("D-pad up", "Quests"),
        ("X", Car),
        ("D-pad down", Repairs),
        ("B", Drift),
        ("LB RB", "Turn signals"),
        ("Y", "Camera"),
        ("Right stick + left stick", "Look up, down"),
        (HintsShown.Button, Hide),
        ("Start", Menu),
    };

    public static readonly (string Key, string Text)[] FlyingButtons =
    {
        ("Left stick", "Move"),
        ("Right stick", "Look"),
        ("LT", "Down"),
        ("RT", "Up"),
        ("RB", "Faster"),
        ("Y", "Back to the car"),
        ("Back", "Map"),
        ("X", Car),
        ("D-pad down", Repairs),
        (HintsShown.Button, Hide),
        ("Start", Menu),
    };

    /// <summary>In the circle of an event, such as the demolition derby: what starts it, and then the question whether to, because it moves everybody.</summary>
    public static (string Key, string Text)[] Event(string name) => [("Enter", $"{name}: start")];
    public static (string Key, string Text)[] EventButtons(string name) => [("A", $"{name}: start")];
    public static readonly (string Key, string Text)[] EventAsked = { ("Enter", "Start it now for all players"), ("Esc", "Not now") };
    public static readonly (string Key, string Text)[] EventAskedButtons = { ("A", "Start it now for all players"), ("B", "Not now") };

    /// <summary>On the button that is there for some seconds after Z has marked something, which a click takes too.</summary>
    public static readonly (string Key, string Text)[] Marked = [("N", "Add a note")];
    public static readonly (string Key, string Text)[] MarkedButtons = [("Press left stick", "Add a note")];

    /// <summary>At a bed, below the hour to wake up at.</summary>
    public static readonly (string Key, string Text)[] Sleeping = [("A D", "Hour"), ("Enter", "Sleep"), ("Esc", "Leave")];
    public static readonly (string Key, string Text)[] SleepingButtons = [("D-pad", "Hour"), ("A", "Sleep"), ("B", "Leave")];

    /// <summary>For those in an event: without what is off until it is over, see Online.Held.</summary>
    public static readonly (string Key, string Text)[] InEvent = [.. Driving.Where(k => k.Key is not ("G" or "F" or "R"))];
    public static readonly (string Key, string Text)[] InEventButtons = [.. DrivingButtons.Where(k => k.Key is not ("X" or "D-pad down"))];

    const int Outline = 3;
    readonly ContainerRuntime _keys, _buttons;
    readonly List<(ContainerRuntime Cap, TextRuntime Letter, string Button)> _caps = new();     // of the buttons, with their names on an Xbox pad
    PadKind _kind;
    public ContainerRuntime All { get; } = Bare();

    public KeyHints(float left, float bottom, Palette colors, (string Key, string Text)[] keys, (string Key, string Text)[] buttons)
    {
        (All.Width, All.WidthUnits, All.Height, All.HeightUnits, All.ChildrenLayout) = (0, DimensionUnitType.RelativeToChildren, 0, DimensionUnitType.RelativeToChildren, ChildrenLayout.TopToBottomStack);
        All.Anchor(Anchor.BottomLeft);
        (All.X, All.Y) = (left, -bottom);
        All.AddChild(_keys = Column(colors, keys));
        All.AddChild(_buttons = Column(colors, buttons, _caps));
        _buttons.Visible = false;
    }

    public bool Buttons
    {
        set
        {
            if (value != _buttons.Visible) (_keys.Visible, _buttons.Visible) = (!value, value);
        }
    }
    /// <summary>The gamepad in use: its buttons are named as they are printed on it.</summary>
    public PadKind Kind
    {
        set
        {
            if (value == _kind) return;
            _kind = value;
            foreach (var (cap, letter, button) in _caps) Name(cap, letter, PadNames.Of(button, value));
        }
    }
    /// <summary>Whether the row with these words is there.</summary>
    public void Show(string text, bool on)
    {
        foreach (var column in new[] { _keys, _buttons })
            foreach (var row in column.Children.Cast<GraphicalUiElement>().Where(r => ((TextRuntime)r.Children[1]).Text == text)) row.Visible = on;
    }
    /// <summary>A row that says something else from now on.</summary>
    public void Say(string was, string now)
    {
        foreach (var column in new[] { _keys, _buttons })
            foreach (var words in column.Children.Select(r => (TextRuntime)((GraphicalUiElement)r).Children[1]).Where(w => w.Text == was)) words.Text = ((TextRuntime)words.Children[0]).Text = now;
    }

    /// <summary>For tests: the caps in view.</summary>
    internal string Seen => string.Join(", ", (_buttons.Visible ? _buttons : _keys).Children.Where(r => ((GraphicalUiElement)r).Visible).Select(r => ((GraphicalUiElement)((GraphicalUiElement)r).Children[0]).Children.OfType<TextRuntime>().First().Text));

    /// <summary>A cap is a square around one letter, and as wide as it takes around more.</summary>
    static void Name(ContainerRuntime cap, TextRuntime letter, string key)
    {
        (cap.Width, cap.WidthUnits) = key.Length > 1 ? (12, DimensionUnitType.RelativeToChildren) : (21, DimensionUnitType.Absolute);
        letter.Text = key;
    }

    static ContainerRuntime Column(Palette colors, (string Key, string Text)[] keys, List<(ContainerRuntime, TextRuntime, string)>? caps = null)
    {
        var all = Bare();
        (all.Width, all.WidthUnits, all.Height, all.HeightUnits) = (0, DimensionUnitType.RelativeToChildren, 0, DimensionUnitType.RelativeToChildren);
        (all.ChildrenLayout, all.StackSpacing) = (ChildrenLayout.TopToBottomStack, 4);
        foreach (var (key, text) in keys)
        {
            var row = Bare();
            (row.Width, row.WidthUnits, row.Height, row.ChildrenLayout, row.StackSpacing) = (0, DimensionUnitType.RelativeToChildren, 21, ChildrenLayout.LeftToRightStack, 7);
            all.AddChild(row);
            var cap = Bare();
            cap.Height = 21;
            row.AddChild(cap);
            Fill(cap, -2.5f, 7, Ink);
            Fill(cap, 0, 5, colors["chrome"].Mid);
            var letter = Text(15, Ink);
            letter.Anchor(Anchor.Center);
            cap.AddChild(letter);
            Name(cap, letter, key);
            caps?.Add((cap, letter, key));
            // the outline of a letter covers part of the letter before it, so the words lie on top once more
            var outlined = Text(16, Color.White, text);
            (outlined.OutlineThickness, outlined.Y) = (Outline, 1);
            row.AddChild(outlined);
            var name = Text(16, Color.White, text);
            name.X = Outline;                                                    // an outline moves the letters to the right by its thickness
            outlined.AddChild(name);
        }
        return all;
    }
}
