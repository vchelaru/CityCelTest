using System.Buffers.Binary;
using System.IO.Compression;
using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;

namespace CityCelTest;

/// <summary>Writes a picture as a PNG with the zlib of .NET. Texture2D.SaveAsPng packs it in C#, which takes several times as long.</summary>
static class Png
{
    const int Each = 4;                                             // bytes of a pixel: red, green, blue, alpha

    public static void Save(string path, Color[] pixels, int wide, int high)
    {
        using var file = File.Create(path);
        file.Write([0x89, .. "PNG\r\n"u8, 0x1a, (byte)'\n']);
        var head = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(head, wide);
        BinaryPrimitives.WriteInt32BigEndian(head.AsSpan(4), high);
        (head[8], head[9]) = (8, 6);                                // bits of a color, and that there are four
        Part(file, "IHDR"u8, head);
        using var packed = new MemoryStream();
        using (var zip = new ZLibStream(packed, CompressionLevel.Optimal, true)) Rows(zip, MemoryMarshal.AsBytes(pixels.AsSpan()), wide * Each, high);
        Part(file, "IDAT"u8, packed.GetBuffer().AsSpan(0, (int)packed.Length));
        Part(file, "IEND"u8, []);
    }

    /// <summary>Each row as how it differs from the one above it or from the pixel before, whichever is less: that packs best.</summary>
    static void Rows(Stream to, ReadOnlySpan<byte> all, int wide, int high)
    {
        const byte before = 1, above = 2;
        byte[] left = new byte[wide + 1], up = new byte[wide + 1];
        (left[0], up[0]) = (before, above);
        for (int y = 0; y < high; y++)
        {
            var row = all.Slice(y * wide, wide);
            int lefts = 0, ups = 0;
            for (int i = 0; i < wide; i++)
            {
                byte a = (byte)(row[i] - (i < Each ? 0 : row[i - Each])), b = (byte)(row[i] - (y == 0 ? 0 : all[(y - 1) * wide + i]));
                (left[i + 1], up[i + 1]) = (a, b);
                lefts += Math.Abs((sbyte)a == sbyte.MinValue ? 127 : (sbyte)a);
                ups += Math.Abs((sbyte)b == sbyte.MinValue ? 127 : (sbyte)b);
            }
            to.Write(lefts < ups ? left : up);
        }
    }

    static void Part(Stream to, ReadOnlySpan<byte> name, ReadOnlySpan<byte> what)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, what.Length);
        to.Write(number);
        to.Write(name);
        to.Write(what);
        uint sum = ~Sum(Sum(~0u, name), what);
        BinaryPrimitives.WriteUInt32BigEndian(number, sum);
        to.Write(number);
    }

    static readonly uint[] Sums = Enumerable.Range(0, 256).Select(n =>
    {
        uint c = (uint)n;
        for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xedb88320 ^ c >> 1 : c >> 1;
        return c;
    }).ToArray();
    static uint Sum(uint sum, ReadOnlySpan<byte> of)
    {
        foreach (byte b in of) sum = Sums[(byte)(sum ^ b)] ^ sum >> 8;
        return sum;
    }
}
