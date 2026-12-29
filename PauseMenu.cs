using Gum.DataTypes;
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

/// <summary>The window that Esc opens over whatever is on screen. Everything stands still behind it. Drawn with Gum, like the screen with the cars.</summary>
public sealed class PauseMenu
{
    const float Edge = 26, Each = 58;

    readonly ContainerRuntime _root = Bare();
    readonly Layer _layer = new();                                              // not one of Gum's own, so that it is drawn alone: the map and the free camera show no dashboard
    readonly List<(RectangleRuntime Mark, TextRuntime Text, Action Do)> _rows = new();
    readonly Palette _palette;
    int _chosen;
    (float, float) _canvas;

    /// <summary>After the dashboard, which starts Gum. exit: null where a game can't close itself.</summary>
    public PauseMenu(Palette palette, Action? exit)
    {
        _palette = palette;
        _root.Dock(Dock.Fill);
        _root.AddToManagers(SystemManagers.Default, _layer);
        var all = Bare();
        _root.AddChild(all);
        Panel(all, 16, palette);
        Tab(all, 22, -22, 24, palette).Text = "Paused";
        Row(all, "Resume", () => Open = false);
        if (exit != null) Row(all, "Exit", exit);
        (all.Width, all.Height) = (430, 88 + _rows.Count * Each);
        all.Anchor(Anchor.Center);
        var foot = Text(15, palette["chrome"].Mid, _rows.Count > 1 ? "W, S: choose     Enter: do it     Esc: resume" : "Enter or Esc: resume");
        all.AddChild(foot);
        foot.Anchor(Anchor.Bottom);
        foot.Y = -20;
    }

    public bool Open { get; private set; }

    internal void Show(bool open)
    {
        Open = open;
        Choose(0);
    }

    void Row(ContainerRuntime all, string name, Action action)
    {
        int number = _rows.Count;
        var row = new ContainerRuntime { X = Edge, Y = 36 + number * Each, Width = -2 * Edge, WidthUnits = DimensionUnitType.RelativeToParent, Height = Each - 6 };
        all.AddChild(row);
        var mark = Fill(row, 0, 10, _palette["indigo"].Mid);
        var text = Text(23, Color.White, name);
        row.AddChild(text);
        text.Anchor(Anchor.Center);
        row.Click += (_, _) => action();
        row.RollOn += (_, _) => Choose(number);
        _rows.Add((mark, text, action));
    }

    void Choose(int row)
    {
        _chosen = row;
        for (int i = 0; i < _rows.Count; i++)
        {
            _rows[i].Mark.FillColor = i == row ? _palette["orange"].Mid : _palette["indigo"].Mid;
            _rows[i].Text.Color = i == row ? Ink : Color.White;
        }
    }

    /// <summary>Opens, closes and chooses. Whether the keys and the pad were for this window, also those that just closed it.</summary>
    public bool Keys(KeyboardState keys, KeyboardState last, GamePadState pad, GamePadState lastPad)
    {
        bool Pressed(Key k) => keys.IsKeyDown(k) && last.IsKeyUp(k);
        bool Pushed(Buttons b) => pad.IsButtonDown(b) && lastPad.IsButtonUp(b);
        bool was = Open;
        if (Pressed(Key.Escape) || Pushed(Buttons.Start))
            Show(!was);
        else if (was)
        {
            int by = (Pressed(Key.S) || Pressed(Key.Down) || Pushed(Buttons.DPadDown) ? 1 : 0) - (Pressed(Key.W) || Pressed(Key.Up) || Pushed(Buttons.DPadUp) ? 1 : 0);
            if (by != 0) Choose((_chosen + by + _rows.Count) % _rows.Count);
            if (Pressed(Key.Enter) || Pushed(Buttons.A)) _rows[_chosen].Do();
        }
        return was || Open;
    }

    /// <summary>Over the finished picture. Only this window gets the mouse, and no time passes for the rest of Gum.</summary>
    public void Draw(GameTime time)
    {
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
