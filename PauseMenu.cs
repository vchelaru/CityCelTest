using Gum.DataTypes;
using Gum.Forms.Controls;
using Gum.Forms.DefaultVisuals.V3;
using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Gum;
using RenderingLibrary;
using RenderingLibrary.Graphics;
using static CityCelTest.Panels;
using Key = Microsoft.Xna.Framework.Input.Keys;

namespace CityCelTest;

/// <summary>What the window of Esc needs to know about playing together, and what it can do about it.</summary>
public interface ITogether
{
    /// <summary>Hosting, joined, or about to be.</summary>
    bool On { get; }
    /// <summary>What there is to say while it is on, or why it is over.</summary>
    IReadOnlyList<string> Lines { get; }
    /// <summary>To show the address of this computer. Null when that is no use, or done.</summary>
    Action? ShowAddress { get; }
    /// <summary>What is in the boxes: what was typed there the last time.</summary>
    string[] Typed { get; }
    /// <summary>Whether Host would work now. If not, Lines say why.</summary>
    bool CanHost();
    void Host();
    void Join();
    void Leave();
}

/// <summary>The window that Esc opens over whatever is on screen. Everything stands still behind it, but not in a game with others. Drawn with Gum, like the screen with the cars.</summary>
public sealed class PauseMenu
{
    const float Edge = 26, Each = 58, Line = 24;
    public const int Name = 0, Address = 1, Code = 2;                           // in Typed

    enum Page { Main, Host, Join }

    readonly ContainerRuntime _root = Bare();
    readonly Layer _layer = new();                                              // not one of Gum's own, so that it is drawn alone: the map and the free camera show no dashboard
    readonly List<(RectangleRuntime? Mark, TextRuntime? Text, TextBox? Box, Action Do, Action<int>? Turn)> _rows = new();
    readonly Palette _palette;
    readonly Action _restart;
    readonly Action? _exit;
    readonly ITogether? _together;
    readonly Sharpness? _sharpness;
    ContainerRuntime? _all;
    Page _page;
    int _chosen;
    LetterField? _letters;                                                      // while a gamepad types into the box _typing
    int _typing;
    bool _buttons;
    TextRuntime _foot = null!;
    string _made = "";                                                          // what the window says now
    (float, float) _canvas;

    /// <summary>After the dashboard, which starts Gum. exit: null where a game can't close itself. together: null where nobody else can join. sharpness: null for a window without that row.</summary>
    public PauseMenu(Palette palette, Action restart, Action? exit, ITogether? together = null, Sharpness? sharpness = null)
    {
        (_palette, _restart, _exit, _together, _sharpness) = (palette, restart, exit, together, sharpness);
        _root.Dock(Dock.Fill);
        _root.AddToManagers(SystemManagers.Default, _layer);
        Make();
    }

    public bool Open { get; private set; }
    /// <summary>The gamepad was used last, so the words name its buttons.</summary>
    public bool Buttons
    {
        set
        {
            if (value == _buttons) return;
            _buttons = value;
            _foot.Text = Foot;
        }
    }
    internal string Foot => _letters != null ? _buttons ? "A: type     X: erase     B: done" : "Enter or Esc: done" : _rows[_chosen].Turn != null ? _buttons ? "D-pad: choose, change     A: next     B: resume" : "W, S: choose     A, D: change     Esc: resume" : _buttons ? _page != Page.Main ? "D-pad: choose     A: go on     B: back" : _rows.Count > 1 ? "D-pad: choose     A: do it     B: resume" : "A or B: resume"
        : _page != Page.Main ? "Up, Down: choose     Enter: go on     Esc: back" : _rows.Count > 1 ? "W, S: choose     Enter: do it     Esc: resume" : "Enter or Esc: resume";

    /// <summary>For tests: the middle of the row with this text.</summary>
    internal (float X, float Y) Middle(string row) => _rows.First(r => r.Text?.Text == row).Text!.Parent is GraphicalUiElement r ? ((r.AbsoluteLeft + r.AbsoluteRight) / 2, (r.AbsoluteTop + r.AbsoluteBottom) / 2) : default;

    internal void Show(bool open)
    {
        Open = open;
        Go(Page.Main);
    }

    void Go(Page page)
    {
        (_page, _letters) = (page, null);
        Make();
        Choose(0);
    }

    string Says => $"{_page} {_together?.On} {_together?.ShowAddress != null} {string.Join('\n', _together?.Lines ?? [])}";

    void Make()
    {
        _made = Says;
        foreach (var r in _rows) if (r.Box != null) r.Box.IsFocused = false;
        _rows.Clear();
        if (_all != null) _all.Parent = null;
        var all = _all = Bare();
        _root.AddChild(all);
        Panel(all, 16, _palette);
        bool on = _together?.On == true;
        Tab(all, 22, -22, 24, _palette).Text = _page switch { Page.Host => "Host a game", Page.Join => "Join a game", _ => on ? "Playing together" : "Paused" };
        float y = 36;
        all.Width = _page == Page.Main && _together is not { Lines.Count: > 0 } ? 430 : 520;                     // first, because the lines wrap in it
        foreach (var line in _together?.Lines ?? [])
        {
            var text = Text(17, Color.White);
            (text.IsBbCodeEnabled, text.Text) = (false, line);                  // names are in it, which others chose
            (text.X, text.Y, text.Width, text.WidthUnits) = (Edge, y, -2 * Edge, DimensionUnitType.RelativeToParent);
            all.AddChild(text);
            y += text.GetAbsoluteHeight() + 4;
        }
        if (y > 36) y += 8;
        if (_page == Page.Main)
        {
            Row("Resume", () => Open = false);
            Row("Restart", () => { Open = false; _restart(); });
            if (on)
            {
                if (_together!.ShowAddress is { } show) Row("Show my address", show);
                Row("Leave the game", _together.Leave);
            }
            else if (_together != null)
            {
                Row("Host a game", () => { if (_together.CanHost()) Go(Page.Host); });
                Row("Join a game", () => Go(Page.Join));
            }
            if (_sharpness != null)
            {
                int number = _rows.Count;
                Row(_sharpness.Text, () => Turn(1), Turn);
                void Turn(int by)
                {
                    _sharpness.Turn(by);
                    _rows[number].Text!.Text = _sharpness.Text;
                }
            }
            if (_exit != null) Row("Exit", _exit);
        }
        else
        {
            if (Shown(Name)) Box("Your name", "Player", Name, Online.Party.LongestName);
            if (_page == Page.Join)
            {
                if (Shown(Address)) Box("Address of the host", "192.168.1.20", Address, 60);
                if (Shown(Code)) Box("Code", "on the host's screen", Code, 12);
            }
        }
        if (_letters != null) y += _letters.Make(all, Edge, y + 4) + 8;
        else if (_page != Page.Main)
        {
            Row(_page == Page.Host ? "Start" : "Join", () => { if (_page == Page.Host) _together!.Host(); else _together!.Join(); Go(Page.Main); });
            Row("Back", () => Go(Page.Main));
        }
        all.Height = y + 52;
        all.Anchor(Anchor.Center);
        var foot = _foot = Text(15, _palette["chrome"].Mid);
        all.AddChild(foot);
        foot.Anchor(Anchor.Bottom);
        foot.Y = -20;
        Choose(Math.Min(_chosen, _rows.Count - 1));

        bool Shown(int box) => _letters == null || box == _typing;
        ContainerRuntime Place()
        {
            var row = new ContainerRuntime { X = Edge, Y = y, Width = -2 * Edge, WidthUnits = DimensionUnitType.RelativeToParent, Height = Each - 6 };
            all.AddChild(row);
            y += Each;
            return row;
        }
        void Row(string name, Action action, Action<int>? turn = null)
        {
            int number = _rows.Count;
            var row = Place();
            var mark = Fill(row, 0, 10, _palette["indigo"].Mid);
            var text = Text(23, Color.White, name);
            row.AddChild(text);
            text.Anchor(Anchor.Center);
            row.Click += (_, _) => action();
            row.RollOn += (_, _) => { if (_rows[_chosen].Box == null) Choose(number); };          // not while somebody types
            _rows.Add((mark, text, null, action, turn));
        }
        void Box(string name, string hint, int typed, int most)
        {
            int number = _rows.Count;
            var row = Place();
            var text = Text(18, Color.White, name);
            row.AddChild(text);
            text.Anchor(Anchor.Left);
            var box = new TextBox { Width = 270, Height = 40, MaxLength = most, Placeholder = hint, Text = _together!.Typed[typed] };
            box.Visual.Anchor(Anchor.Right);
            ((TextBoxVisual)box.Visual).BackgroundColor = Ink;
            box.TextChanged += (_, _) => _together.Typed[typed] = box.Text ?? "";
            box.GotFocus += (_, _) => { if (_chosen != number) Choose(number); };
            row.AddChild(box.Visual);
            _rows.Add((null, null, box, () => Choose(number + 1), null));
        }
    }

    void Choose(int row)
    {
        _chosen = row;
        for (int i = 0; i < _rows.Count; i++)
        {
            var (mark, text, box, _, _) = _rows[i];
            if (box != null)
            {
                bool on = i == row && Open;
                if (box.IsFocused != on) box.IsFocused = on;
                continue;
            }
            mark!.FillColor = i == row ? _palette["orange"].Mid : _palette["indigo"].Mid;
            text!.Color = i == row ? Ink : Color.White;
        }
        _foot.Text = Foot;
    }

    /// <summary>Opens, closes and chooses. Whether the keys and the pad were for this window, also those that just closed it.</summary>
    public bool Keys(KeyboardState keys, KeyboardState last, PadPress push, GamePadState pad, float seconds)
    {
        bool Pressed(Key k) => keys.IsKeyDown(k) && last.IsKeyUp(k);
        bool was = Open;
        if (was && _letters is { } letters)
        {
            if (Pressed(Key.Escape) || Pressed(Key.Enter) || push.B || push.Start)
            {
                _letters = null;
                Make();
                Choose(_typing + 1);
                return true;
            }
            letters.Step(push, pad, seconds);
            var box = _rows[0].Box!;
            var text = box.Text ?? "";
            if (push.A && text.Length < box.MaxLength) box.Text = text + letters.Letter;
            if (push.X && text != "") box.Text = text[..^1];
            if (push.A || push.X) box.CaretIndex = box.Text!.Length;
            return true;
        }
        if (Pressed(Key.Escape) || push.Start || was && push.B)
        {
            if (was && _page != Page.Main) Go(Page.Main);
            else Show(!was);
        }
        else if (was)
        {
            bool types = _rows[_chosen].Box != null;
            int by = (Pressed(Key.S) && !types || Pressed(Key.Down) || push.Down > 0 ? 1 : 0) - (Pressed(Key.W) && !types || Pressed(Key.Up) || push.Down < 0 ? 1 : 0);
            if (by != 0) Choose((_chosen + by + _rows.Count) % _rows.Count);
            int turn = (Pressed(Key.D) || Pressed(Key.Right) || push.Right > 0 ? 1 : 0) - (Pressed(Key.A) || Pressed(Key.Left) || push.Right < 0 ? 1 : 0);
            if (turn != 0) _rows[_chosen].Turn?.Invoke(turn);
            if (push.A && types) Type(_chosen);
            else if (Pressed(Key.Enter) || push.A) _rows[_chosen].Do();
        }
        return was || Open;
    }

    /// <summary>Only what fits into each box. The boxes are the first rows, in the order of Typed.</summary>
    void Type(int box)
    {
        _typing = box;
        _letters = box switch
        {
            Address => new("0123456789.:", 12, _palette),
            Code => new(Online.Host.Letters, 9, _palette),
            _ => new("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 ", 13, _palette),
        };
        Make();
        Choose(0);
    }

    /// <summary>For tests: what A types now.</summary>
    internal char? Letter => _letters?.Letter;
    /// <summary>For tests: what is on the window, and what is marked.</summary>
    internal string Seen => !Open ? "closed" : _letters != null ? $"{_page} types {_typing}" : $"{_page} {(_rows[_chosen].Text?.Text ?? $"box {_chosen}")}";

    /// <summary>Over the finished picture. Only this window gets the mouse, and no time passes for the rest of Gum.</summary>
    public void Draw(GameTime time)
    {
        if (_made != Says) Make();
        GumService.Default.Update(time, _root);
        var canvas = (GraphicalUiElement.CanvasWidth, GraphicalUiElement.CanvasHeight);
        if (canvas != _canvas)                                                  // Gum follows the size of the window only with what is in its own root
        {
            _canvas = canvas;
            _root.UpdateLayout();
        }
        SystemManagers.Default.Draw(_layer);
    }
}
