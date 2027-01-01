using Gum.GueDeriving;
using Microsoft.Xna.Framework;
using RenderingLibrary.Graphics;

namespace CityCelTest;

/// <summary>The dark of a scene or of sleep: one black rectangle of Gum on a layer of its own, over the whole picture. What is drawn before it goes dark with it and need not know.</summary>
sealed class DarkCover
{
    static readonly Layer _layer = new();
    const float Beyond = 2;                                                     // over each edge of the picture, since Gum smooths the edges of a shape
    readonly RectangleRuntime _black = new() { X = -Beyond, Y = -Beyond, Height = 720 + 2 * Beyond, IsFilled = true, StrokeWidth = 0 };

    public DarkCover() => Hud.Add(_black, _layer);

    /// <summary>dark: 0 to 1. picture: the size of what is drawn into now.</summary>
    public void Draw(float dark, Point picture)
    {
        int alpha = (int)MathF.Round(255 * Covers.Black(dark));
        if (alpha == 0) return;
        // from the picture and not docked: Gum hears of a new size of the window some frames late, and a strip of the street would show until then
        _black.Width = 720f * picture.X / picture.Y + 2 * Beyond;
        _black.FillColor = new Color(0, 0, 0, alpha);
        Hud.Draw(_layer, picture);
    }
}
