using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using static CityCelTest.Panels;

namespace CityCelTest;

/// <summary>Letters in rows, to type with a gamepad: the D-pad or the left stick chooses one. Goes on while it is held, and from one edge to the other.</summary>
sealed class LetterField(string letters, int wide, Palette palette)
{
    const float Tall = 38, Repeats = .35f, Every = .09f;                        // the last two in s: until a push that is held counts again, and from then on
    readonly List<(RectangleRuntime Mark, TextRuntime Text)> _cells = new();
    int _at;
    float _wait;

    public char Letter => letters[_at];
    int Rows => (letters.Length + wide - 1) / wide;

    /// <summary>Into a window, this far from its sides and top. Gives how tall it is.</summary>
    public float Make(ContainerRuntime window, float edge, float y)
    {
        _cells.Clear();
        float each = (window.Width - 2 * edge) / wide;
        for (int i = 0; i < letters.Length; i++)
        {
            var cell = Bare();
            (cell.X, cell.Y, cell.Width, cell.Height) = (edge + i % wide * each, y + i / wide * Tall, each - 4, Tall - 4);
            window.AddChild(cell);
            var mark = Fill(cell, 0, Corner.Letter, Blue(palette));
            var text = letters[i] == ' ' ? Text(Size.Space, Color.White, "space") : Text(Size.Letter, Color.White, letters[i].ToString());
            cell.AddChild(text);
            text.Anchor(Anchor.Center);
            _cells.Add((mark, text));
        }
        Mark();
        return Rows * Tall;
    }

    public void Step(PadPress push, GamePadState pad, float seconds)
    {
        var stick = pad.ThumbSticks.Left;
        int Way(Buttons plus, Buttons minus) => (pad.IsButtonDown(plus) ? 1 : 0) - (pad.IsButtonDown(minus) ? 1 : 0);
        bool aside = MathF.Abs(stick.X) > MathF.Abs(stick.Y), far = MathF.Max(MathF.Abs(stick.X), MathF.Abs(stick.Y)) > .5f;
        int right = far && aside ? MathF.Sign(stick.X) : Way(Buttons.DPadRight, Buttons.DPadLeft), down = far && !aside ? -MathF.Sign(stick.Y) : Way(Buttons.DPadDown, Buttons.DPadUp);
        if (push.Right != 0 || push.Down != 0) { Move(push.Right, push.Down); _wait = Repeats; }
        else if (right == 0 && down == 0) _wait = Repeats;
        else if ((_wait -= seconds) <= 0) { Move(right, down); _wait = Every; }
    }

    void Move(int right, int down)
    {
        int row = (_at / wide + down + Rows) % Rows, there = Math.Min(wide, letters.Length - row * wide);
        _at = row * wide + (Math.Min(_at % wide, there - 1) + right + there) % there;
        Mark();
    }

    void Mark()
    {
        for (int i = 0; i < _cells.Count; i++) (_cells[i].Mark.FillColor, _cells[i].Text.Color) = i == _at ? (Orange(palette), Ink) : (Blue(palette), Color.White);
    }
}
