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

    /// <summary>Of a choice, or of a quest in the list. Back takes the mouse, and Mark shows that it is chosen.</summary>
    sealed record Row(ContainerRuntime Back, RectangleRuntime Mark, TextRuntime Text, TextRuntime? Number = null);
    sealed record ListRow(ContainerRuntime Back, RectangleRuntime Mark, TextRuntime Text, TextRuntime Step, RectangleRuntime Badge, TextRuntime State, TextRuntime Shown);
    /// <summary>Fit: after its choices changed.</summary>
    sealed record Box(DialogBox Dialog, TextRuntime Name, TextRuntime Text, ContainerRuntime More, ContainerRuntime Answers, Row[] Rows, Face Face, Action? Fit = null);
    /// <summary>Of who speaks. Unknown is there as long as nobody has drawn them. Ring: the circles around it. Room: how far the text moves into its place when nobody speaks.</summary>
    sealed record Face(SpriteRuntime Picture, CircleRuntime[] Ring, float Room)
    {
        public bool Gone;
    }
    sealed record Hint(ContainerRuntime All, ContainerRuntime Key, TextRuntime Text);
    sealed record QuestPlate(ContainerRuntime All, TextRuntime Title, TextRuntime Step, TipLine Tip);
    /// <summary>A line of the goal plate while a drive can earn a tip: "Tip ¥490", a thin bar that empties with the time, and the time that is left. Has: the white part, cut straight where it ends.</summary>
    sealed record TipLine(ContainerRuntime Row, TextRuntime Yen, ContainerRuntime Bar, ContainerRuntime Has, RectangleRuntime White, TextRuntime Time)
    {
        public long Shown = -1;
        public int Within, Second;
        public float Wide;
    }
    /// <summary>At the end of a quest. Rows: what it paid, what repairs cost, and the money now.</summary>
    sealed record Wrap(ContainerRuntime All, TextRuntime Title, (ContainerRuntime Row, TextRuntime Yen)[] Rows);
    sealed record QuestList(ContainerRuntime All, ListRow[] Rows, TextRuntime Foot)
    {
        public readonly List<Quest> Quests = new();
        public int First, Chosen;
    }

    const float Edge = 14, TalkHeight = 194, RadioText = 54;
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
        Panel(all, Corner.Talk, _palette);
        var face = Portrait(all, 26, 25, 144, 162);
        var text = Text(Size.Story, Color.White);
        (text.Name, text.X, text.Y, text.Width, text.WidthUnits, text.Height, text.HeightUnits) = ("TextInstance", 200, 38, -270, DimensionUnitType.RelativeToParent, 128, DimensionUnitType.Absolute);
        text.TextOverflowVerticalMode = TextOverflowVerticalMode.TruncateLine;
        all.AddChild(text);
        var name = Tab(all, 192, -20, Size.Speaker, _palette);

        var answers = Bare();
        (answers.Width, answers.MaxWidth, answers.WidthUnits, answers.Height, answers.HeightUnits) = (-2 * Edge, 560, DimensionUnitType.RelativeToParent, 13, DimensionUnitType.RelativeToChildren);
        answers.Anchor(Anchor.BottomRight);
        (answers.X, answers.Y) = (-Edge, -Edge - TalkHeight - 14);
        _root.AddChild(answers);
        Panel(answers, Corner.Talk, _palette);
        var stack = Stack(answers, 12);
        var rows = Enumerable.Range(1, 4).Select(i => Answer(stack, i, Size.Answer, 9)).ToArray();
        var more = More(all, -40, -30);                                          // before the DialogBox, which looks for it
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
        Panel(all, Corner.Plate, _palette);
        var face = Portrait(all, 17, 19, 74, 87);
        var name = Text(Size.Label, Orange(_palette));
        (name.X, name.Y) = (106, 18);
        var line = Bare();                                       // the speaker's name with what it is beside it
        (line.Width, line.WidthUnits, line.Height, line.HeightUnits, line.X, line.Y) = (0, DimensionUnitType.RelativeToChildren, 0, DimensionUnitType.RelativeToChildren, 106, 17);
        (line.ChildrenLayout, line.StackSpacing) = (ChildrenLayout.LeftToRightStack, 8);
        all.AddChild(line);
        (name.X, name.Y) = (0, 0);
        line.AddChild(name);
        var on = Text(Size.Small, Chrome(_palette));
        (on.Text, on.Y) = ("on the radio", 2);
        line.AddChild(on);
        var text = Text(Size.Line, Color.White);
        (text.Name, text.X, text.Y, text.Width, text.WidthUnits, text.Height, text.HeightUnits) = ("TextInstance", 106, 41, -150, DimensionUnitType.RelativeToParent, RadioText, DimensionUnitType.Absolute);
        text.TextOverflowVerticalMode = TextOverflowVerticalMode.TruncateLine;
        all.AddChild(text);

        var answers = Bare();
        (answers.X, answers.Y, answers.Width, answers.WidthUnits, answers.Height, answers.HeightUnits) = (106, 46 + RadioText, -130, DimensionUnitType.RelativeToParent, 0, DimensionUnitType.RelativeToChildren);
        (answers.ChildrenLayout, answers.WrapsChildren, answers.StackSpacing) = (ChildrenLayout.LeftToRightStack, true, 8);
        all.AddChild(answers);
        var rows = Enumerable.Range(1, 4).Select(i => Answer(answers, i, Size.AnswerSmall, 6, true)).ToArray();
        var more = More(all, -28, -20);
        return new(new DialogBox(all), name, text, more, answers, rows, face, () => all.Height = 58 + RadioText + (answers.Visible ? answers.AbsoluteHeight + 6 : 0));
    }

    QuestPlate MakeQuest()
    {
        var all = Bare();
        (all.X, all.Y, all.Width, all.Height, all.HeightUnits) = (Edge, 36, 312, 17, DimensionUnitType.RelativeToChildren);
        all.Visible = false;
        _driving.AddChild(all);
        Panel(all, Corner.Plate, _palette);
        var stack = Stack(all, 16);
        var title = Text(Size.Label, Orange(_palette));
        var step = Text(Size.Goal, Color.White);
        foreach (var t in new[] { title, step })
        {
            (t.X, t.Width, t.WidthUnits) = (8, -16, DimensionUnitType.RelativeToParent);
            stack.AddChild(t);
        }
        stack.StackSpacing = 3;
        return new(all, title, step, MakeTip(stack));
    }

    const float TipWide = 312 - 32 - 16, TipHigh = 22, BarHigh = 14;

    TipLine MakeTip(ContainerRuntime stack)
    {
        var row = Bare();
        (row.X, row.Y, row.Width, row.Height, row.Visible) = (8, 2, TipWide, TipHigh, false);
        stack.AddChild(row);
        var tip = Text(Size.Label, Chrome(_palette), "Tip");
        var yen = Text(Size.Label, Yellow(_palette));
        var time = Text(Size.Label, Color.White);
        foreach (var t in new[] { tip, yen, time }) row.AddChild(t);
        yen.X = tip.GetAbsoluteWidth() + 5;
        time.Anchor(Anchor.TopRight);
        // the bar of a bill, thin: Ink, and white what is left of the time. One shape: its right end is cut straight while it empties
        var bar = Bare();
        (bar.Y, bar.Height) = ((TipHigh - BarHigh) / 2 - 1, BarHigh);
        row.AddChild(bar);
        Fill(bar, 0, Corner.TimeBar, Ink);
        var has = Bare();
        (has.X, has.Y, has.Height, has.ClipsChildren) = (3, 3, BarHigh - 6, true);
        bar.AddChild(has);
        var white = new RectangleRuntime { CornerRadius = Corner.TimeLeft, IsFilled = true, FillColor = Color.White, StrokeWidth = 0, Height = BarHigh - 6 };
        has.AddChild(white);
        return new(row, yen, bar, has, white, time);
    }

    /// <summary>For tests: how high the goal plate is, and how much of the bar of a tip is white: "50 of 150".</summary>
    internal float GoalHigh => _quest.All.GetAbsoluteHeight();
    internal string TipBar => FormattableString.Invariant($"{_quest.Tip.Has.Width:0} of {_quest.Tip.White.Width:0}");

    /// <summary>The tip of this drive in the goal plate, or none. The bar lies between the yen and the widest time that it will show, so that it keeps its place while the time counts.</summary>
    void ShowTip((long Yen, int Within, float Left)? earns)
    {
        var line = _quest.Tip;
        bool shows = earns is { Left: > 0 };
        if (line.Row.Visible != shows) line.Row.Visible = shows;
        if (earns is not { } tip || !shows) return;
        if (line.Shown != tip.Yen || line.Within != tip.Within)
        {
            (line.Shown, line.Within, line.Second) = (tip.Yen, tip.Within, -1);
            line.Yen.Text = ShopPanel.Yen(tip.Yen);
            line.Time.Text = Story.Clock(tip.Within);
            float from = line.Yen.X + line.Yen.GetAbsoluteWidth() + 10;
            (line.Bar.X, line.Bar.Width) = (from, TipWide - from - 10 - line.Time.GetAbsoluteWidth());
            line.White.Width = line.Bar.Width - 6;
            line.Wide = -1;
        }
        if ((int)MathF.Ceiling(tip.Left) is var second && second != line.Second) line.Time.Text = Story.Clock(line.Second = second);
        float wide = MathF.Round(line.White.Width * tip.Left / tip.Within * 4) / 4;       // in quarters of a unit: Gum lays the plate out anew for each other width
        if (wide != line.Wide) line.Has.Width = line.Wide = wide;
    }

    Wrap MakeWrap()
    {
        // beside the keys, over the sky and not over the road
        var all = Bare();
        (all.X, all.Y, all.Width, all.Height, all.HeightUnits) = (338, Edge, 312, 17, DimensionUnitType.RelativeToChildren);
        all.Visible = false;
        _driving.AddChild(all);
        Panel(all, Corner.Plate, _palette);
        var stack = Stack(all, 16);
        stack.StackSpacing = 5;
        var title = Text(Size.WrapUp, Orange(_palette));
        (title.X, title.Width, title.WidthUnits) = (8, -16, DimensionUnitType.RelativeToParent);
        stack.AddChild(title);
        var done = Text(Size.Label, Green, "Done!");
        done.X = 8;
        stack.AddChild(done);
        return new(all, title, [Line("Paid to you", Green), Line("Repairs", Red)]);

        (ContainerRuntime, TextRuntime) Line(string what, Color color)
        {
            var line = Bare();
            (line.X, line.Width, line.WidthUnits, line.Height, line.HeightUnits) = (8, -16, DimensionUnitType.RelativeToParent, 0, DimensionUnitType.RelativeToChildren);
            stack.AddChild(line);
            line.AddChild(Text(Size.Label, Color.White, what));
            var yen = Text(Size.WrapUp, color);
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
        Panel(all, Corner.Window, _palette);
        Tab(all, 22, -22, Size.Row, _palette).Text = "Quests";
        var stack = Stack(all, 28);
        var foot = Text(Size.Small, Chrome(_palette));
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
            var mark = Fill(back, 2, Corner.QuestRow, Blue(_palette));
            var title = Text(Size.RowNow, Color.White);
            (title.X, title.Y, title.Width, title.WidthUnits, title.MaxNumberOfLines) = (20, 12, -220, DimensionUnitType.RelativeToParent, 1);
            title.TextOverflowHorizontalMode = TextOverflowHorizontalMode.EllipsisLetter;
            back.AddChild(title);
            var step = Text(Size.Step, Chrome(_palette));
            (step.X, step.Y, step.Width, step.WidthUnits) = (20, 43, -160, DimensionUnitType.RelativeToParent);
            back.AddChild(step);
            var badge = new RectangleRuntime { Width = 100, Height = 28, CornerRadius = Corner.Badge, IsFilled = true, StrokeWidth = 0 };
            badge.Anchor(Anchor.TopRight);
            (badge.X, badge.Y) = (-16, 11);
            back.AddChild(badge);
            var state = Text(Size.Small, Ink);
            badge.AddChild(state);
            state.Anchor(Anchor.Center);
            var shown = Text(Size.Small, Yellow(_palette));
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
    Face Portrait(ContainerRuntime parent, float x, float y, float size, float room)
    {
        float thin = Math.Max(size / 144, .75f);
        var ring = new[] { (0f, Ink), (4, Chrome(_palette)), (9, Ink), (11, Blue(_palette)) }.Select(c => new CircleRuntime { X = x + c.Item1 * thin, Y = y + c.Item1 * thin, Width = size - 2 * c.Item1 * thin, Height = size - 2 * c.Item1 * thin, IsFilled = true, FillColor = c.Item2, StrokeWidth = 0 }).ToArray();
        foreach (var circle in ring) parent.AddChild(circle);
        float edge = 11 * thin;
        var picture = new SpriteRuntime { X = x + edge, Y = y + edge, WidthUnits = DimensionUnitType.Absolute, HeightUnits = DimensionUnitType.Absolute, Width = size - 2 * edge, Height = size - 2 * edge, Visible = false };
        parent.AddChild(picture);
        return new(picture, ring, room);
    }

    /// <summary>The pictures are round already, see art/portraits.py. Who has none has the face of art/nobody.py.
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
        if (!note) face.Picture.SourceFileName = CityFiles.Portrait(speaker, mood) ?? CityFiles.Nobody;
        face.Picture.Visible = !note;
    }

    /// <summary>small: only as wide as its text.</summary>
    Row Answer(ContainerRuntime parent, int number, int size, float room, bool small = false)
    {
        var back = Bare();
        (back.HasEvents, back.Height, back.HeightUnits) = (true, room, DimensionUnitType.RelativeToChildren);
        (back.Width, back.WidthUnits) = small ? (12, DimensionUnitType.RelativeToChildren) : (0, DimensionUnitType.RelativeToParent);
        parent.AddChild(back);
        if (small) Fill(back, 0, Corner.AnswerEdge, Ink);
        var mark = Fill(back, small ? 2 : 1, Corner.Answer, small ? Blue(_palette) : Orange(_palette));
        mark.Visible = small;
        var n = Text(size - 2, Yellow(_palette));
        (n.Text, n.X, n.Y) = (number.ToString(), small ? 12 : 18, room + 1);
        back.AddChild(n);
        var text = Text(size, Color.White);
        (text.X, text.Y) = (small ? 32 : 48, room);
        if (small) text.MaxWidth = 380;
        else (text.Width, text.WidthUnits) = (-64, DimensionUnitType.RelativeToParent);
        back.AddChild(text);
        return new(back, mark, text, n);
    }

    void Lit(Row row, bool on)
    {
        row.Mark.Visible = on;
        row.Text.Color = on ? Ink : Color.White;
        row.Number!.Color = on ? Ink : Yellow(_palette);
    }

    /// <summary>What says that there is more: a triangle, made of bars.</summary>
    ContainerRuntime More(ContainerRuntime parent, float x, float y)
    {
        var all = Bare();
        (all.Name, all.Width, all.Height) = ("ContinueIndicatorInstance", 24, 16);
        all.Anchor(Anchor.BottomRight);
        (all.X, all.Y) = (x, y);
        for (int i = 0; i < 8; i++) all.AddChild(new RectangleRuntime { X = i * 1.5f, Y = i * 2, Width = 24 - i * 3, Height = 2.5f, IsFilled = true, FillColor = Yellow(_palette), StrokeWidth = 0 });
        parent.AddChild(all);
        return all;
    }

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
        var font = text.Any(c => c >= Japan) ? Japanese : Latin;
        if (to.Font == font) return;
        to.Text = "";                                                           // the old text isn't for the new font
        to.Font = font;
        to.LineHeightMultiplier = font == Japanese ? .8f : 1;                   // its lines are a quarter higher than Arial's, and as many have to fit
    }

    static void Write(TextRuntime to, string text)
    {
        SetFont(to, text);
        if (to.Text != text) to.Text = text;
    }
}
