using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>Several pictures in one, at half their size, row by row. It saves itself when it has all of them, which may come from more than one run.</summary>
public sealed class Sheet(string path, int columns, int count)
{
    readonly Color[]?[] _cells = new Color[]?[count];

    public void Add(GraphicsDevice device, int cell, Color[] pixels)
    {
        _cells[cell] = pixels;
        if (_cells.Contains(null)) return;
        const int gap = 4;
        int w = device.PresentationParameters.BackBufferWidth, h = device.PresentationParameters.BackBufferHeight, rows = (count + columns - 1) / columns;
        int wide = columns * (w / 2 + gap) - gap, high = rows * (h / 2 + gap) - gap;
        var all = new Color[wide * high];
        Array.Fill(all, Color.Black);
        for (int c = 0; c < count; c++)
            for (int y = 0; y < h / 2; y++)
                for (int x = 0; x < w / 2; x++)
                {
                    int i = y * 2 * w + x * 2;
                    Color p = _cells[c]![i], q = _cells[c]![i + 1], r = _cells[c]![i + w], s = _cells[c]![i + w + 1];
                    all[(c / columns * (h / 2 + gap) + y) * wide + c % columns * (w / 2 + gap) + x] = new((p.R + q.R + r.R + s.R + 2) / 4, (p.G + q.G + r.G + s.G + 2) / 4, (p.B + q.B + r.B + s.B + 2) / 4);
                }
        using var t = new Texture2D(device, wide, high);
        t.SetData(all);
        using var f = File.Create(path);
        t.SaveAsPng(f, wide, high);
    }
}
