using Gum.DataTypes;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using static CityCelTest.Panels;

namespace CityCelTest;

/// <summary>
/// MOCK. Three looks of the tip that a pizza in time pays, for the user to choose from: nothing here is the feature. CityCli/Tests/TipMockRun.cs feeds it made-up values and takes the pictures.
/// Look 1: a bar in the goal plate that empties, with the time. Look 2: the time as a line of the goal plate. Look 3: a round timer in the goal plate, without a number.
/// </summary>
static class TipMock
{
    /// <summary>MOCK: the words of the gain in the money plate instead of its sum; a second line after "\n".</summary>
    internal static string? Gain;

    internal static string Time(double seconds) => $"{(int)Math.Ceiling(seconds) / 60}:{(int)Math.Ceiling(seconds) % 60:00}";

    /// <summary>
    /// MOCK: a line of an offer in parts of several colors. "|" parts them, "y:" is Yellow and "c:" Chrome, and what follows a tab stands at the right edge.
    /// Returns its height, or 0 for a line of the usual kind.
    /// </summary>
    internal static float Line(ContainerRuntime all, string line, float edge, float y, Palette colors)
    {
        if (!line.Contains('|') && !line.Contains('\t')) return 0;
        string[] sides = line.Split('\t');
        for (int side = 0; side < sides.Length; side++)
        {
            var row = Bare();
            (row.Width, row.WidthUnits, row.Height, row.HeightUnits, row.ChildrenLayout) = (0, DimensionUnitType.RelativeToChildren, 0, DimensionUnitType.RelativeToChildren, ChildrenLayout.LeftToRightStack);
            all.AddChild(row);
            if (side == 1) row.Anchor(Anchor.TopRight);
            (row.X, row.Y) = (side == 1 ? -edge : edge, y);
            bool gap = false;                                                   // a space at an end of a text has no width
            foreach (string part in sides[side].Split('|'))
            {
                string words = part.Length > 1 && part[1] == ':' ? part[2..] : part;
                var text = Text(17, part.StartsWith("y:") ? colors["yellow"].Mid : part.StartsWith("c:") ? colors["chrome"].Mid : Color.White, words.Trim());
                if (gap || words.StartsWith(' ')) text.X = 5;
                gap = words.EndsWith(' ');
                row.AddChild(text);
            }
        }
        return 21;
    }
}

public sealed partial class StoryView
{
    GraphicalUiElement? _tipRow, _tipDial;

    /// <summary>MOCK: the tip in the goal plate in one of the three looks, with so many seconds left of so many. Look 0, or no time left: the plate as it is today.</summary>
    internal void MockTip(int look, double left, double of, long yen)
    {
        var stack = (ContainerRuntime)_quest.Title.Parent!;
        if (_tipRow != null) _tipRow.Parent = null;
        if (_tipDial != null) _tipDial.Parent = null;
        (_tipRow, _tipDial) = (null, null);
        bool shows = look > 0 && left > 0;
        foreach (var t in new[] { _quest.Title, _quest.Step }) t.Width = shows && look == 3 ? -16 - 58 : -16;
        if (!shows) return;
        float part = (float)(left / of);
        const float wide = 312 - 32 - 16, high = 22;
        var row = Bare();
        (row.X, row.Y, row.Width, row.Height) = (8, 2, wide, high);
        stack.AddChild(_tipRow = row);
        var tip = Text(17, Rim, "Tip ");
        var pay = Text(17, Yellow, ShopPanel.Yen(yen));
        row.AddChild(tip);
        row.AddChild(pay);
        pay.X = tip.GetAbsoluteWidth() + 5;                                     // a space at the end of a text has no width
        float words = pay.X + pay.GetAbsoluteWidth();
        if (look == 3)
        {
            // a round timer at the right of the plate: what is left of the time is white, and goes clockwise
            const float size = 50;
            var dial = Bare();
            (dial.Width, dial.Height) = (size, size);
            _quest.All.AddChild(_tipDial = dial);
            dial.Anchor(Anchor.Right);
            dial.X = -22;
            dial.AddChild(new CircleRuntime { Width = size, Height = size, IsFilled = true, FillColor = Ink, StrokeWidth = 0 });
            float r = size / 2 - 5;
            dial.AddChild(new ArcRuntime { X = 5, Y = 5, Width = 2 * r, Height = 2 * r, Thickness = r, StartAngle = 90, SweepAngle = 360 * part, Color = Color.White });
            return;
        }
        var time = Text(17, Color.White, TipMock.Time(left));
        row.AddChild(time);
        time.Anchor(Anchor.TopRight);
        if (look == 2) return;
        // the bar of a bill, thin: Ink, and white what is left of the time. One shape: its right end is cut straight while it empties
        float from = words + 10, barWide = wide - from - 10 - time.GetAbsoluteWidth(), barHigh = 14;
        var bar = Bare();
        (bar.X, bar.Y, bar.Width, bar.Height) = (from, (high - barHigh) / 2 - 1, barWide, barHigh);
        row.AddChild(bar);
        Fill(bar, 0, 7, Ink);
        var has = Bare();
        (has.X, has.Y, has.Width, has.Height, has.ClipsChildren) = (3, 3, (barWide - 6) * part, barHigh - 6, true);
        bar.AddChild(has);
        has.AddChild(new RectangleRuntime { CornerRadius = 4, IsFilled = true, FillColor = Color.White, StrokeWidth = 0, Width = barWide - 6, Height = barHigh - 6 });
    }
}
