using Gum.DataTypes;
using Gum.Forms.Controls.Games;
using Gum.GueDeriving;
using Gum.Managers;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using RenderingLibrary.Graphics;
using Stories;
using static CityCelTest.Panels;

namespace CityCelTest;

/// <summary>How the story looks: navy with the rim of the dials, and orange for what matters. Another look changes only this file.</summary>
public sealed partial class StoryView
{
    static readonly Color Pale = new(160, 170, 200), Done = new(120, 214, 150), Failed = new(240, 120, 124);
    Color Navy => _palette["indigo"].Shade;
    Color Bright => _palette["indigo"].Mid;
    Color Orange => _palette["orange"].Mid;
    Color Yellow => _palette["yellow"].Mid;
    Color Rim => _palette["chrome"].Mid;

    /// <summary>Of a choice, or of a quest in the list. Back takes the mouse, and Mark shows that it is chosen.</summary>
    sealed record Row(ContainerRuntime Back, RectangleRuntime Mark, TextRuntime Text, TextRuntime? Number = null);
    sealed record ListRow(ContainerRuntime Back, RectangleRuntime Mark, TextRuntime Text, TextRuntime Step, RectangleRuntime Badge, TextRuntime State, TextRuntime Shown);
    /// <summary>Fit: after its choices changed.</summary>
    sealed record Box(DialogBox Dialog, TextRuntime Name, TextRuntime Text, ContainerRuntime More, ContainerRuntime Answers, Row[] Rows, Face Face, Action? Fit = null);
    /// <summary>Of who speaks. Unknown is there as long as nobody has drawn them. Ring: the circles around it. Room: how far the text moves into its place when nobody speaks.</summary>
    sealed record Face(SpriteRuntime Picture, TextRuntime Unknown, CircleRuntime[] Ring, float Room)
    {
        public bool Gone;
    }
    sealed record Hint(ContainerRuntime All, ContainerRuntime Key, TextRuntime Text);
    sealed record QuestPlate(ContainerRuntime All, TextRuntime Title, TextRuntime Step);
    /// <summary>At the end of a quest. Rows: what it paid, what repairs cost, and the money now.</summary>
    sealed record Wrap(ContainerRuntime All, TextRuntime Title, (ContainerRuntime Row, TextRuntime Yen)[] Rows);
    sealed record QuestList(ContainerRuntime All, ListRow[] Rows, TextRuntime Foot)
    {
        public readonly List<Quest> Quests = new();
        public int First, Chosen;
    }

    const float Edge = 14, TalkHeight = 194, RadioText = 54;
    /// <summary>The lines of a talk: where the first begins, how high each is with its rule below, and how high the font of the hand makes a line of that size by itself.</summary>
    const float TalkTop = 34, TalkLine = 36, HandLine = 39;
    const int TalkLines = 4;
    /// <summary>How much of the height of the picture the box of a talk covers, from below.</summary>
    internal static float TalkCovers => (Edge + TalkHeight) / GraphicalUiElement.CanvasHeight;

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
        // a ruled slip of paper: what people say is written on it by hand
        var slip = Slip();
        slip.Dock(Dock.Fill);
        all.AddChild(slip);
        for (int i = 0; i < TalkLines; i++)
        {
            var rule = new RectangleRuntime { X = 3, Y = TalkTop + (i + 1) * TalkLine + 3, Width = -6, WidthUnits = DimensionUnitType.RelativeToParent, Height = 2, IsFilled = true, FillColor = Rule, StrokeWidth = 0 };
            all.AddChild(rule);
        }
        var face = Portrait(all, 26, 25, 144, 162, paper: true);
        var text = Text(27, PaperInk);
        (text.Font, text.LineHeightMultiplier) = (HandFont, TalkLine / HandLine);
        (text.Name, text.X, text.Y, text.Width, text.WidthUnits, text.Height, text.HeightUnits) = ("TextInstance", 200, TalkTop, -270, DimensionUnitType.RelativeToParent, TalkLines * TalkLine, DimensionUnitType.Absolute);
        text.TextOverflowVerticalMode = TextOverflowVerticalMode.TruncateLine;
        all.AddChild(text);
        var name = SealTab(all, 196, -20, 23);

        var answers = Bare();
        (answers.Width, answers.MaxWidth, answers.WidthUnits, answers.Height, answers.HeightUnits) = (-2 * Edge, 560, DimensionUnitType.RelativeToParent, 13, DimensionUnitType.RelativeToChildren);
        answers.Anchor(Anchor.BottomRight);
        (answers.X, answers.Y) = (-Edge, -Edge - TalkHeight - 14);
        _root.AddChild(answers);
        Panel(answers, 14, _palette);
        var stack = Stack(answers, 12);
        var rows = Enumerable.Range(1, 4).Select(i => Answer(stack, i, 22, 9)).ToArray();
        var more = More(all, -40, -30, Seal);                                    // before the DialogBox, which looks for it
        return new(new DialogBox(all), name, text, more, answers, rows, face);
    }

    Box MakeRadio()
    {
        // between the quest and the clock
        var all = Bare();
        (all.Name, all.X, all.Y, all.Width, all.WidthUnits, all.MaxWidth, all.Height) = ("Radio", 338, Edge, -482, DimensionUnitType.RelativeToParent, 798, 58 + RadioText);
        all.HasEvents = true;
        all.Visible = false;
        _root.AddChild(all);
        Panel(all, 12, _palette);
        var face = Portrait(all, 17, 19, 74, 87);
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
        var more = More(all, -28, -20);
        return new(new DialogBox(all), name, text, more, answers, rows, face, () => all.Height = 58 + RadioText + (answers.Visible ? answers.AbsoluteHeight + 6 : 0));
    }

    QuestPlate MakeQuest()
    {
        var all = Bare();
        (all.X, all.Y, all.Width, all.Height, all.HeightUnits) = (Edge, 36, 312, 17, DimensionUnitType.RelativeToChildren);
        all.Visible = false;
        _driving.AddChild(all);
        Panel(all, 12, _palette);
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

    Wrap MakeWrap()
    {
        // beside the keys, over the sky and not over the road
        var all = Bare();
        (all.X, all.Y, all.Width, all.Height, all.HeightUnits) = (338, Edge, 312, 17, DimensionUnitType.RelativeToChildren);
        all.Visible = false;
        _driving.AddChild(all);
        Panel(all, 12, _palette);
        var stack = Stack(all, 16);
        stack.StackSpacing = 5;
        var title = Text(19, Yellow);
        (title.X, title.Width, title.WidthUnits) = (8, -16, DimensionUnitType.RelativeToParent);
        stack.AddChild(title);
        var done = Text(17, Done, "Done!");
        done.X = 8;
        stack.AddChild(done);
        return new(all, title, [Line("Paid to you", Done), Line("Repairs", Failed), Line("Your money", Color.White)]);

        (ContainerRuntime, TextRuntime) Line(string what, Color color)
        {
            var line = Bare();
            (line.X, line.Width, line.WidthUnits, line.Height, line.HeightUnits) = (8, -16, DimensionUnitType.RelativeToParent, 0, DimensionUnitType.RelativeToChildren);
            stack.AddChild(line);
            line.AddChild(Text(17, Color.White, what));
            var yen = Text(19, color);
            yen.Anchor(Anchor.TopRight);
            line.AddChild(yen);
            return (line, yen);
        }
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
        Panel(all, 16, _palette);
        Tab(all, 22, -22, 24, _palette).Text = "Quests";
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
            title.TextOverflowHorizontalMode = TextOverflowHorizontalMode.EllipsisLetter;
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

    /// <summary>Between the map and the dials: the key, and what it does here.</summary>
    Hint MakeHint()
    {
        var (all, key, text) = Prompt("Enter", Edge, _palette);
        _driving.AddChild(all);
        return new(all, key, text);
    }

    // ------------------------------------------------------------ what they are made of
    static ContainerRuntime Stack(ContainerRuntime parent, float inside)
    {
        var stack = Bare();
        (stack.X, stack.Y, stack.Width, stack.WidthUnits, stack.Height, stack.HeightUnits) = (inside, inside, -2 * inside, DimensionUnitType.RelativeToParent, 0, DimensionUnitType.RelativeToChildren);
        stack.ChildrenLayout = ChildrenLayout.TopToBottomStack;
        parent.AddChild(stack);
        return stack;
    }

    /// <summary>The place for a picture of who speaks.</summary>
    Face Portrait(ContainerRuntime parent, float x, float y, float size, float room, bool paper = false)
    {
        float thin = Math.Max(size / 144, .75f);
        var ring = (paper ? new[] { (0f, PaperInk), (2.5f, Color.White), (8.5f, PaperInk), (11, new Color(0x7C, 0xC3, 0xD6)) } : new[] { (0f, Ink), (4, Rim), (9, Ink), (11, Bright) }).Select(c => new CircleRuntime { X = x + c.Item1 * thin, Y = y + c.Item1 * thin, Width = size - 2 * c.Item1 * thin, Height = size - 2 * c.Item1 * thin, IsFilled = true, FillColor = c.Item2, StrokeWidth = 0 }).ToArray();
        foreach (var circle in ring) parent.AddChild(circle);
        var empty = Text((int)(size * .4f), Rim);
        empty.Text = "?";
        (empty.XOrigin, empty.YOrigin, empty.X, empty.Y) = (HorizontalAlignment.Center, VerticalAlignment.Center, x + size / 2, y + size / 2);
        parent.AddChild(empty);
        float edge = 11 * thin;
        var picture = new SpriteRuntime { X = x + edge, Y = y + edge, WidthUnits = DimensionUnitType.Absolute, HeightUnits = DimensionUnitType.Absolute, Width = size - 2 * edge, Height = size - 2 * edge, Visible = false };
        parent.AddChild(picture);
        return new(picture, empty, ring, room);
    }

    /// <summary>The pictures are round already, see art/portraits.py.
    /// text: beside the face. A line without a speaker is a note: no face, and the text begins where the face was.</summary>
    static void Show(Face face, TextRuntime text, string speaker, string mood)
    {
        bool note = speaker == "";
        if (face.Gone != note)
        {
            face.Gone = note;
            foreach (var circle in face.Ring) circle.Visible = !note;
            (text.X, text.Width) = note ? (text.X - face.Room, text.Width + face.Room) : (text.X + face.Room, text.Width - face.Room);
        }
        var file = note ? null : CityFiles.Portrait(speaker, mood);
        if (file != null) face.Picture.SourceFileName = file;
        (face.Picture.Visible, face.Unknown.Visible) = (file != null, file == null && !note);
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
    ContainerRuntime More(ContainerRuntime parent, float x, float y, Color? color = null)
    {
        var all = Bare();
        (all.Name, all.Width, all.Height) = ("ContinueIndicatorInstance", 24, 16);
        all.Anchor(Anchor.BottomRight);
        (all.X, all.Y) = (x, y);
        for (int i = 0; i < 8; i++) all.AddChild(new RectangleRuntime { X = i * 1.5f, Y = i * 2, Width = 24 - i * 3, Height = 2.5f, IsFilled = true, FillColor = color ?? Yellow, StrokeWidth = 0 });
        parent.AddChild(all);
        return all;
    }

    /// <summary>The name of who speaks as a red seal over the upper edge of a slip, as wide as its text.</summary>
    static TextRuntime SealTab(ContainerRuntime parent, float x, float y, int size)
    {
        var tab = Bare();
        (tab.X, tab.Y, tab.Width, tab.WidthUnits, tab.Height, tab.Rotation) = (x, y, 34, DimensionUnitType.RelativeToChildren, size + 15, SealTurn);
        parent.AddChild(tab);
        Fill(tab, 0, 7, Paper);
        var line = new RectangleRuntime { CornerRadius = 5, IsFilled = true, FillColor = Paper, StrokeColor = Seal, StrokeWidth = 3 };
        line.Dock(Dock.Fill);
        (line.Width, line.Height) = (-5, -5);
        tab.AddChild(line);
        var text = Round(size, Seal);
        tab.AddChild(text);
        text.Anchor(Anchor.Center);
        text.Y = -1;
        return text;
    }
    /// <summary>Degrees the seal is turned. 0 keeps its letters on whole pixels.</summary>
    internal static float SealTurn = 2;

    // ------------------------------------------------------------ letters
    const char Japan = '\u2E80';                                               // from here on Arial has none
    /// <summary>The first Japanese text takes a sixth of a second to make its font, so that happens while loading.</summary>
    public void Prepare(IEnumerable<char> letters)
    {
        var text = new string(letters.Where(c => c >= Japan).Distinct().ToArray());
        if (text != "") foreach (var t in new[] { _talk.Text, _radio.Text }) Write(t, text);
    }

    /// <summary>A text with Japanese letters has all its letters from that font, so that they fit together.</summary>
    static void SetFont(TextRuntime to, string text)
    {
        if (to.Font is HandFont or RoundFont) return;                           // the fonts of paper have both kinds of letters
        var font = text.Any(c => c >= Japan) ? Japanese : Latin;
        if (to.Font == font) return;
        to.Text = "";                                                           // the old text isn't for the new font
        to.Font = font;
        to.LineHeightMultiplier = font == Japanese ? .8f : 1;                   // its lines are a quarter higher than Arial's, and as many have to fit
    }

    /// <summary>Amounts of money in it get their color by themselves.</summary>
    string Marked(TextRuntime to, string text) => to.Font == HandFont ? PaperMoney(text, (int)to.FontSize) : Panels.Money(text, Yellow);

    void Write(TextRuntime to, string text)
    {
        SetFont(to, text);
        text = Marked(to, text);
        if (to.Text != text) to.Text = text;
    }
}
