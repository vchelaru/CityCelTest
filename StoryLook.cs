using Gum.DataTypes;
using Gum.Forms.Controls.Games;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using KernSmith.Gum;
using Microsoft.Xna.Framework;
using RenderingLibrary.Graphics;
using Stories;

namespace CityCelTest;

/// <summary>How the story looks: navy with the rim of the dials, and orange for what matters. Another look changes only this file.</summary>
public sealed partial class StoryView
{
    static readonly Color Ink = new(26, 28, 44), Pale = new(160, 170, 200), Done = new(120, 214, 150), Failed = new(240, 120, 124);
    Color Navy => _palette["indigo"].Shade;
    Color Bright => _palette["indigo"].Mid;
    Color Orange => _palette["orange"].Mid;
    Color Yellow => _palette["yellow"].Mid;
    Color Rim => _palette["chrome"].Mid;

    /// <summary>Of a choice, or of a quest in the list. Back takes the mouse, and Mark shows that it is chosen.</summary>
    sealed record Row(ContainerRuntime Back, RectangleRuntime Mark, TextRuntime Text, TextRuntime? Number = null);
    sealed record ListRow(ContainerRuntime Back, RectangleRuntime Mark, TextRuntime Text, TextRuntime Step, RectangleRuntime Badge, TextRuntime State, TextRuntime Shown);
    /// <summary>Fit: after its choices changed.</summary>
    sealed record Box(DialogBox Dialog, TextRuntime Name, TextRuntime Text, ContainerRuntime More, ContainerRuntime Answers, Row[] Rows, Action? Fit = null);
    sealed record QuestPlate(ContainerRuntime All, TextRuntime Title, TextRuntime Step);
    sealed record QuestList(ContainerRuntime All, ListRow[] Rows, TextRuntime Foot)
    {
        public readonly List<Quest> Quests = new();
        public int First, Chosen;
    }

    const float Edge = 14, TalkHeight = 194, RadioText = 54;

    // ------------------------------------------------------------ the parts
    Box MakeTalk()
    {
        var all = Bare();
        (all.Name, all.Width, all.WidthUnits, all.MaxWidth, all.Height) = ("Talk", -2 * Edge, DimensionUnitType.RelativeToParent, 1252, TalkHeight);
        all.Anchor(Anchor.Bottom);
        all.Y = -Edge;
        all.HasEvents = true;
        all.Visible = false;
        _root.AddChild(all);
        Panel(all, 14);
        Portrait(all, 26, 25, 144);
        var text = Text(27, Color.White);
        (text.Name, text.X, text.Y, text.Width, text.WidthUnits, text.Height, text.HeightUnits) = ("TextInstance", 200, 38, -270, DimensionUnitType.RelativeToParent, 128, DimensionUnitType.Absolute);
        text.TextOverflowVerticalMode = TextOverflowVerticalMode.TruncateLine;
        all.AddChild(text);
        var name = Tab(all, 192, -20, 22);

        var answers = Bare();
        (answers.Width, answers.MaxWidth, answers.WidthUnits, answers.Height, answers.HeightUnits) = (-2 * Edge, 560, DimensionUnitType.RelativeToParent, 13, DimensionUnitType.RelativeToChildren);
        answers.Anchor(Anchor.BottomRight);
        (answers.X, answers.Y) = (-Edge, -Edge - TalkHeight - 14);
        _root.AddChild(answers);
        Panel(answers, 14);
        var stack = Stack(answers, 12);
        var rows = Enumerable.Range(1, 4).Select(i => Answer(stack, i, 22, 9)).ToArray();
        return new(new DialogBox(all), name, text, More(all, -40, -30), answers, rows);
    }

    Box MakeRadio()
    {
        // between the quest and the clock
        var all = Bare();
        (all.Name, all.X, all.Y, all.Width, all.WidthUnits, all.MaxWidth, all.Height) = ("Radio", 338, Edge, -482, DimensionUnitType.RelativeToParent, 798, 58 + RadioText);
        all.HasEvents = true;
        all.Visible = false;
        _root.AddChild(all);
        Panel(all, 12);
        Portrait(all, 17, 19, 74);
        var name = Text(17, Orange);
        (name.X, name.Y) = (106, 18);
        var line = Bare();                                       // the speaker's name with what it is beside it
        (line.Width, line.WidthUnits, line.Height, line.HeightUnits, line.X, line.Y) = (0, DimensionUnitType.RelativeToChildren, 0, DimensionUnitType.RelativeToChildren, 106, 17);
        (line.ChildrenLayout, line.StackSpacing) = (ChildrenLayout.LeftToRightStack, 8);
        all.AddChild(line);
        (name.X, name.Y) = (0, 0);
        line.AddChild(name);
        var on = Text(15, Rim);
        (on.Text, on.Y) = ("on the radio", 2);
        line.AddChild(on);
        var text = Text(21, Color.White);
        (text.Name, text.X, text.Y, text.Width, text.WidthUnits, text.Height, text.HeightUnits) = ("TextInstance", 106, 41, -150, DimensionUnitType.RelativeToParent, RadioText, DimensionUnitType.Absolute);
        text.TextOverflowVerticalMode = TextOverflowVerticalMode.TruncateLine;
        all.AddChild(text);

        var answers = Bare();
        (answers.X, answers.Y, answers.Width, answers.WidthUnits, answers.Height, answers.HeightUnits) = (106, 46 + RadioText, -130, DimensionUnitType.RelativeToParent, 0, DimensionUnitType.RelativeToChildren);
        (answers.ChildrenLayout, answers.WrapsChildren, answers.StackSpacing) = (ChildrenLayout.LeftToRightStack, true, 8);
        all.AddChild(answers);
        var rows = Enumerable.Range(1, 4).Select(i => Answer(answers, i, 18, 6, true)).ToArray();
        return new(new DialogBox(all), name, text, More(all, -28, -20), answers, rows, () => all.Height = 58 + RadioText + (answers.Visible ? answers.AbsoluteHeight + 6 : 0));
    }

    QuestPlate MakeQuest()
    {
        var all = Bare();
        (all.X, all.Y, all.Width, all.Height, all.HeightUnits) = (Edge, 36, 312, 17, DimensionUnitType.RelativeToChildren);
        all.Visible = false;
        _root.AddChild(all);
        Panel(all, 12);
        var stack = Stack(all, 16);
        var title = Text(17, Yellow);
        var step = Text(16, Color.White);
        foreach (var t in new[] { title, step })
        {
            (t.X, t.Width, t.WidthUnits) = (8, -16, DimensionUnitType.RelativeToParent);
            stack.AddChild(t);
        }
        stack.StackSpacing = 3;
        return new(all, title, step);
    }

    QuestList MakeList()
    {
        const int rows = 6;
        const float each = 78;
        var all = Bare();
        (all.Width, all.Height) = (800, 72 + rows * each);
        all.Anchor(Anchor.Center);
        all.HasEvents = true;
        all.Visible = false;
        _root.AddChild(all);
        Panel(all, 16);
        Tab(all, 22, -22, 24).Text = "Quests";
        var stack = Stack(all, 28);
        var foot = Text(15, Rim);
        foot.Anchor(Anchor.Bottom);
        foot.Y = -18;
        all.AddChild(foot);
        return new(all, Enumerable.Range(0, rows).Select(_ => Entry()).ToArray(), foot);

        ListRow Entry()
        {
            var back = Bare();
            (back.Width, back.WidthUnits, back.Height, back.HasEvents) = (-20, DimensionUnitType.RelativeToParent, each, true);
            back.X = 10;
            stack.AddChild(back);
            var mark = Fill(back, 2, 9, Bright);
            var title = Text(23, Color.White);
            (title.X, title.Y, title.Width, title.WidthUnits, title.MaxNumberOfLines) = (20, 12, -220, DimensionUnitType.RelativeToParent, 1);
            back.AddChild(title);
            var step = Text(18, Rim);
            (step.X, step.Y, step.Width, step.WidthUnits) = (20, 43, -160, DimensionUnitType.RelativeToParent);
            back.AddChild(step);
            var badge = new RectangleRuntime { Width = 100, Height = 28, CornerRadius = 7, IsFilled = true, StrokeWidth = 0 };
            badge.Anchor(Anchor.TopRight);
            (badge.X, badge.Y) = (-16, 11);
            back.AddChild(badge);
            var state = Text(15, Ink);
            badge.AddChild(state);
            state.Anchor(Anchor.Center);
            var shown = Text(15, Yellow);
            shown.Text = "shown";
            shown.Anchor(Anchor.TopRight);
            (shown.X, shown.Y) = (-130, 16);
            back.AddChild(shown);
            return new(back, mark, title, step, badge, state, shown);
        }
    }

    /// <summary>Its lower end stands at the place.</summary>
    ContainerRuntime Marker()
    {
        var all = Bare();
        (all.Width, all.Height, all.XOrigin, all.YOrigin, all.Visible) = (40, 40, HorizontalAlignment.Center, VerticalAlignment.Bottom, false);
        _root.AddChild(all);
        all.AddChild(new CircleRuntime { Width = 40, Height = 40, IsFilled = true, FillColor = Ink, StrokeWidth = 0 });
        all.AddChild(new CircleRuntime { X = 3, Y = 3, Width = 34, Height = 34, IsFilled = true, FillColor = Rim, StrokeWidth = 0 });
        all.AddChild(new CircleRuntime { X = 6, Y = 6, Width = 28, Height = 28, IsFilled = true, FillColor = Orange, StrokeWidth = 0 });
        var mark = Text(24, Ink);
        mark.Text = "!";
        all.AddChild(mark);
        mark.Anchor(Anchor.Center);
        return all;
    }

    // ------------------------------------------------------------ what they are made of
    /// <summary>A container that lets the mouse through.</summary>
    static ContainerRuntime Bare() => new() { HasEvents = false };

    static ContainerRuntime Stack(ContainerRuntime parent, float inside)
    {
        var stack = Bare();
        (stack.X, stack.Y, stack.Width, stack.WidthUnits, stack.Height, stack.HeightUnits) = (inside, inside, -2 * inside, DimensionUnitType.RelativeToParent, 0, DimensionUnitType.RelativeToChildren);
        stack.ChildrenLayout = ChildrenLayout.TopToBottomStack;
        parent.AddChild(stack);
        return stack;
    }

    static RectangleRuntime Fill(ContainerRuntime parent, float inside, float round, Color color)
    {
        var r = new RectangleRuntime { CornerRadius = round, IsFilled = true, FillColor = color, StrokeWidth = 0 };
        r.Dock(Dock.Fill);
        (r.Width, r.Height) = (-2 * inside, -2 * inside);
        parent.AddChild(r);
        return r;
    }

    /// <summary>The rim of the dials around a box.</summary>
    void Panel(ContainerRuntime parent, float round)
    {
        Fill(parent, 0, round, Ink);
        Fill(parent, 4, round - 3, Rim);
        Fill(parent, 9, round - 7, Ink);
        Fill(parent, 11, round - 8, Navy);
    }

    /// <summary>The place for a picture of who speaks.</summary>
    void Portrait(ContainerRuntime parent, float x, float y, float size)
    {
        float thin = Math.Max(size / 144, .75f);
        foreach (var (inside, color) in new[] { (0f, Ink), (4, Rim), (9, Ink), (11, Bright) })
            parent.AddChild(new CircleRuntime { X = x + inside * thin, Y = y + inside * thin, Width = size - 2 * inside * thin, Height = size - 2 * inside * thin, IsFilled = true, FillColor = color, StrokeWidth = 0 });
        var empty = Text((int)(size * .4f), Rim);
        empty.Text = "?";
        (empty.XOrigin, empty.YOrigin, empty.X, empty.Y) = (HorizontalAlignment.Center, VerticalAlignment.Center, x + size / 2, y + size / 2);
        parent.AddChild(empty);
    }

    /// <summary>An orange tab over the upper edge of a box, as wide as its text.</summary>
    TextRuntime Tab(ContainerRuntime parent, float x, float y, int size)
    {
        var tab = Bare();
        (tab.X, tab.Y, tab.Width, tab.WidthUnits, tab.Height) = (x, y, 48, DimensionUnitType.RelativeToChildren, size + 20);
        parent.AddChild(tab);
        Fill(tab, 0, 10, Ink);
        Fill(tab, 4, 7, Orange);
        var text = Text(size, Ink);
        tab.AddChild(text);
        text.Anchor(Anchor.Center);
        return text;
    }

    /// <summary>small: only as wide as its text.</summary>
    Row Answer(ContainerRuntime parent, int number, int size, float room, bool small = false)
    {
        var back = Bare();
        (back.HasEvents, back.Height, back.HeightUnits) = (true, room, DimensionUnitType.RelativeToChildren);
        (back.Width, back.WidthUnits) = small ? (12, DimensionUnitType.RelativeToChildren) : (0, DimensionUnitType.RelativeToParent);
        parent.AddChild(back);
        if (small) Fill(back, 0, 8, Ink);
        var mark = Fill(back, small ? 2 : 1, 7, small ? Bright : Orange);
        mark.Visible = small;
        var n = Text(size - 2, Yellow);
        (n.Text, n.X, n.Y) = (number.ToString(), small ? 12 : 18, room + 1);
        back.AddChild(n);
        var text = Text(size, Color.White);
        (text.X, text.Y) = (small ? 32 : 48, room);
        if (small) text.MaxWidth = 380;
        else (text.Width, text.WidthUnits) = (-64, DimensionUnitType.RelativeToParent);
        back.AddChild(text);
        return new(back, mark, text, n);
    }

    static void Lit(Row row, bool on)
    {
        row.Mark.Visible = on;
        row.Text.Color = on ? Ink : Color.White;
        row.Number!.Color = on ? Ink : new Color(242, 176, 44);
    }

    /// <summary>What says that there is more: a triangle, made of bars.</summary>
    ContainerRuntime More(ContainerRuntime parent, float x, float y)
    {
        var all = Bare();
        (all.Name, all.Width, all.Height) = ("ContinueIndicatorInstance", 24, 16);
        all.Anchor(Anchor.BottomRight);
        (all.X, all.Y) = (x, y);
        for (int i = 0; i < 8; i++) all.AddChild(new RectangleRuntime { X = i * 1.5f, Y = i * 2, Width = 24 - i * 3, Height = 2.5f, IsFilled = true, FillColor = Yellow, StrokeWidth = 0 });
        parent.AddChild(all);
        return all;
    }

    // ------------------------------------------------------------ letters
    const string Latin = "Arial";
    const char Japan = '\u2E80';                                               // from here on Arial has none
    /// <summary>The first of these that the computer has, looked up when a text first needs it. A browser has none, and shows ? for each letter.</summary>
    static readonly Lazy<string> Japanese = new(() => new[] { "Hiragino Sans W6", "Yu Gothic", "Meiryo", "Noto Sans CJK JP", "Noto Sans JP" }.FirstOrDefault(Has) ?? Latin);

    /// <summary>The first Japanese text takes a sixth of a second to make its font, so that happens while loading.</summary>
    public void Prepare(IEnumerable<char> letters)
    {
        var text = new string(letters.Where(c => c >= Japan).Distinct().ToArray());
        if (text != "") foreach (var t in new[] { _talk.Text, _radio.Text }) Write(t, text);
    }

    static bool Has(string font)
    {
        try { return GumFontGenerator.ResolveFamilyFont(font, false, false) != null; }
        catch (KernSmith.FontParsingException) { return false; }
    }

    static TextRuntime Text(int size, Color color) => new()
    {
        Font = Latin, IsBold = true, FontSize = size, Color = color, Text = "",
        WidthUnits = DimensionUnitType.RelativeToChildren, HeightUnits = DimensionUnitType.RelativeToChildren, Width = 0, Height = 0,
    };

    static void SetFont(TextRuntime to, string text)
    {
        var font = text.Any(c => c >= Japan) ? Japanese.Value : Latin;
        if (to.Font == font) return;
        to.Text = "";                                                           // the old text isn't for the new font
        to.IsBold = false;                                                      // Gum looks for a font at each step, and the Japanese one has no bold
        to.Font = font;
        to.IsBold = font == Latin;
    }

    static void Write(TextRuntime to, string text)
    {
        SetFont(to, text);
        if (to.Text != text) to.Text = text;
    }
}
