using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using static CityCelTest.Panels;

namespace CityCelTest;

/// <summary>The keys that a player needs and what they do, in a column above the round map. Without a plate: an outline keeps the words readable on any street.</summary>
static class KeyHints
{
    static readonly string Menu = OperatingSystem.IsBrowser() ? "Menu" : "Menu, play together";

    public static readonly (string Key, string Text)[] Driving =
    {
        ("M", "Map"),
        ("J", "Quests"),
        ("G", "Car"),
        ("F", "Repair, fill up"),
        ("R", "Restart"),
        ("T", "Time"),
        ("C", "Camera"),
        ("V", "Haze"),
        ("K", "Clouds, rain, hail"),
        ("Esc", Menu),
    };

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
        ("G", "Car"),
        ("F", "Repair, fill up"),
        ("R", "Restart"),
        ("T", "Time"),
        ("V", "Haze"),
        ("K", "Clouds, rain, hail"),
        ("Esc", Menu),
    };

    const int Outline = 3;

    /// <summary>bottom: from the lower edge of the window to that of the column.</summary>
    public static ContainerRuntime Make(float left, float bottom, Palette colors, (string Key, string Text)[] keys)
    {
        var all = Bare();
        (all.Width, all.WidthUnits, all.Height, all.HeightUnits) = (0, DimensionUnitType.RelativeToChildren, 0, DimensionUnitType.RelativeToChildren);
        (all.ChildrenLayout, all.StackSpacing) = (ChildrenLayout.TopToBottomStack, 4);
        all.Anchor(Anchor.BottomLeft);
        (all.X, all.Y) = (left, -bottom);
        foreach (var (key, text) in keys)
        {
            var row = Bare();
            (row.Width, row.WidthUnits, row.Height, row.ChildrenLayout, row.StackSpacing) = (0, DimensionUnitType.RelativeToChildren, 21, ChildrenLayout.LeftToRightStack, 7);
            all.AddChild(row);
            var cap = Bare();
            (cap.Width, cap.Height) = (21, 21);
            if (key.Length > 1) (cap.Width, cap.WidthUnits) = (12, DimensionUnitType.RelativeToChildren);
            row.AddChild(cap);
            Fill(cap, -2.5f, 7, Ink);
            Fill(cap, 0, 5, colors["chrome"].Mid);
            var letter = Text(15, Ink, key);
            letter.Anchor(Anchor.Center);
            cap.AddChild(letter);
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
