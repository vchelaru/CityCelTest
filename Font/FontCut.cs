using System.Buffers.Binary;
using System.Text;

/// <summary>
/// Takes the letters out of an OpenType font (with CFF outlines) that no text needs: FontCut font out text...
/// The outlines of the others stay as they are. The file keeps its size, but nearly all of it is zero and packs to almost nothing.
/// </summary>
public static class FontCut
{
    static int Main(string[] args)
    {
        try { File.WriteAllBytes(args[1], Cut(File.ReadAllBytes(args[0]), Used(args[2..].Select(File.ReadAllText)))); return 0; }
        catch (FormatException e) { Console.Error.WriteLine($"error : {e.Message}"); return 1; }
    }

    const int Japan = 0x2E80;
    /// <summary>What every text may use: Latin, Japanese punctuation, hiragana and katakana, and full-width forms.</summary>
    static readonly int[] Always = Range(0x20, 0x17F).Concat(Range(0x2000, 0x206F)).Concat(Range(0x3000, 0x30FF)).Concat(Range(0xFF00, 0xFFEF)).ToArray();
    static IEnumerable<int> Range(int first, int last) => Enumerable.Range(first, last - first + 1);

    /// <summary>The letters that the font keeps for these texts.</summary>
    public static int[] Used(IEnumerable<string> texts) => Always.Concat(texts.SelectMany(t => t.EnumerateRunes()).Select(r => r.Value).Where(c => c >= Japan)).Distinct().Order().ToArray();

    public static byte[] Cut(byte[] font, int[] letters)
    {
        var all = Letters(font);
        if (letters.Where(c => c >= Japan && !Always.Contains(c) && !all.ContainsKey(c)).ToArray() is { Length: > 0 } none)
            throw new FormatException($"the Japanese font has no {string.Join(", ", none.Select(c => $"{new Rune(c)} (U+{c:X4})"))}");
        var kept = letters.Where(all.ContainsKey).ToDictionary(c => c, c => all[c]);
        var glyphs = kept.Values.Append(0).ToHashSet();                         // 0: the box for a letter that is missing

        var tables = Tables(font);
        var result = new List<(string Name, byte[] Data)>();
        foreach (var name in new[] { "CFF ", "OS/2", "cmap", "head", "hhea", "hmtx", "maxp", "name", "post" })
        {
            var data = font.AsSpan(tables[name].At, tables[name].Length).ToArray();
            if (name == "cmap") data = Map(kept);
            else if (name == "CFF ") Outlines(data, glyphs);
            else if (name == "hmtx") for (int g = 0; g < data.Length / 4; g++) if (!glyphs.Contains(g)) data.AsSpan(g * 4, 4).Clear();
            result.Add((name, data));
        }
        return Write(font.AsSpan(0, 4), result);
    }

    /// <summary>The glyph of every letter.</summary>
    public static Dictionary<int, int> Letters(byte[] font)
    {
        int map = Tables(font)["cmap"].At;
        var found = new Dictionary<int, int>();
        for (int i = 0; i < Short(font, map + 2); i++)
        {
            int at = map + Long(font, map + 4 + i * 8 + 4);
            if (Short(font, at) != 12) continue;
            for (int g = 0; g < Long(font, at + 12); g++)
            {
                int group = at + 16 + g * 12, first = Long(font, group), glyph = Long(font, group + 8);
                for (int c = first; c <= Long(font, group + 4); c++) found[c] = glyph + c - first;
            }
        }
        return found;
    }

    /// <summary>What draws this glyph.</summary>
    public static byte[] Outline(byte[] font, int glyph)
    {
        var (at, length) = Tables(font)["CFF "];
        var cff = font.AsSpan(at, length).ToArray();
        var (_, offsets, size, data) = Strings(cff);
        return cff[(data + Number(cff, offsets + glyph * size, size))..(data + Number(cff, offsets + (glyph + 1) * size, size))];
    }

    static Dictionary<string, (int At, int Length)> Tables(byte[] f) =>
        Enumerable.Range(0, Short(f, 4)).Select(i => 12 + i * 16).ToDictionary(p => Encoding.ASCII.GetString(f, p, 4), p => (Long(f, p + 8), Long(f, p + 12)));

    static byte[] Map(Dictionary<int, int> letters)
    {
        // one table, under the names of Unicode and of Windows
        var data = new byte[36 + letters.Count * 12];
        Put(data, 2, 2, 2);
        foreach (var (at, platform, encoding) in new[] { (4, 0, 4), (12, 3, 10) }) { Put(data, at, platform, 2); Put(data, at + 2, encoding, 2); Put(data, at + 4, 20, 4); }
        Put(data, 20, 12, 2);
        Put(data, 24, data.Length - 20, 4);
        Put(data, 32, letters.Count, 4);
        int p = 36;
        foreach (var (letter, glyph) in letters.OrderBy(l => l.Key)) { Put(data, p, letter, 4); Put(data, p + 4, letter, 4); Put(data, p + 8, glyph, 4); p += 12; }
        return data;
    }

    /// <summary>Moves the outlines that stay to the front, and gives the others no length.</summary>
    static void Outlines(byte[] cff, HashSet<int> glyphs)
    {
        var (count, offsets, size, data) = Strings(cff);
        int to = 1, from = 1;
        for (int g = 0; g < count; g++)
        {
            int next = Number(cff, offsets + (g + 1) * size, size);
            Put(cff, offsets + g * size, to, size);
            if (glyphs.Contains(g))
            {
                cff.AsSpan(data + from, next - from).CopyTo(cff.AsSpan(data + to));
                to += next - from;
            }
            from = next;
        }
        Put(cff, offsets + count * size, to, size);
        cff.AsSpan(data + to, from - to).Clear();
    }

    /// <summary>The index with the outlines: how many, where their offsets are, the bytes of each offset, and what they count from.</summary>
    static (int Count, int Offsets, int Size, int Data) Strings(byte[] cff)
    {
        // it follows the index with the font's name; its first entry says where things are, each number before its operator
        int top = Skip(cff, cff[2]), size = cff[top + 2], p = top + 3 + 2 * size, end = p + Number(cff, top + 3 + size, size) - 1, place = 0;
        while (p < end)
        {
            int b = cff[p++];
            if (b == 17) break;                                                 // the outlines
            if (b == 12 || b >= 247) p++;
            else if (b == 28) { place = Short(cff, p); p += 2; }
            else if (b == 29) { place = Long(cff, p); p += 4; }
            else if (b == 30) while (cff[p++] is var n && (n & 15) != 15 && n >> 4 != 15) { }
        }
        int count = Short(cff, place), each = cff[place + 2];
        return (count, place + 3, each, place + 3 + (count + 1) * each - 1);
    }

    static int Skip(byte[] cff, int index)
    {
        int count = Short(cff, index), size = cff[index + 2];
        return count == 0 ? index + 2 : index + 3 + (count + 1) * size - 1 + Number(cff, index + 3 + count * size, size);
    }

    static byte[] Write(ReadOnlySpan<byte> kind, List<(string Name, byte[] Data)> tables)
    {
        static int Whole(int length) => (length + 3) & ~3;
        int at = 12 + tables.Count * 16, power = (int)Math.Log2(tables.Count);
        var file = new byte[at + tables.Sum(t => Whole(t.Data.Length))];
        kind.CopyTo(file);
        Put(file, 4, tables.Count, 2);
        Put(file, 6, 16 << power, 2);
        Put(file, 8, power, 2);
        Put(file, 10, tables.Count * 16 - (16 << power), 2);
        for (int i = 0; i < tables.Count; i++)
        {
            var (name, data) = tables[i];
            data.CopyTo(file, at);
            int sum = 0;
            for (int p = at; p < at + data.Length; p += 4) sum += Long(file, p);
            Encoding.ASCII.GetBytes(name, file.AsSpan(12 + i * 16));
            Put(file, 16 + i * 16, sum, 4);
            Put(file, 20 + i * 16, at, 4);
            Put(file, 24 + i * 16, data.Length, 4);
            at += Whole(data.Length);
        }
        return file;
    }

    static int Short(byte[] f, int at) => BinaryPrimitives.ReadUInt16BigEndian(f.AsSpan(at));
    static int Long(byte[] f, int at) => BinaryPrimitives.ReadInt32BigEndian(f.AsSpan(at));
    static int Number(byte[] f, int at, int size) { int n = 0; for (int i = 0; i < size; i++) n = n << 8 | f[at + i]; return n; }
    static void Put(byte[] f, int at, int value, int size) { for (int i = size - 1; i >= 0; i--, value >>= 8) f[at + i] = (byte)value; }
}
