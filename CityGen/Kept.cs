using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace CityGen;

/// <summary>
/// Results that take long to make, in files that are committed. Each file begins with a hash of all that it was made from, the source files that make it included.
/// When that has changed, the result is made again and the file is written.
/// </summary>
public static class Kept
{
    /// <summary>Null: nothing is kept.</summary>
    public static string? Folder { get; set; }
    /// <summary>The files that were not there or not up to date in this run.</summary>
    public static readonly List<string> Made = new();

    /// <summary>What a file holds. from: everything that it follows from.</summary>
    public static byte[] Get(string name, IEnumerable<string> from, Func<byte[]> make)
    {
        if (Folder == null) return make();
        var path = Path.Combine(Folder, name + ".bin");
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\0', from).Replace("\r", "")));
        if (File.Exists(path) && File.ReadAllBytes(path) is var known && known.AsSpan().StartsWith(hash)) return known[hash.Length..];
        var made = make();
        lock (Made)
        {
            Made.Add(name);
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(path, [.. hash, .. made]);
        }
        return made;
    }

    /// <summary>The text of a source file that its project embeds.</summary>
    public static string Source(Assembly from, string file)
    {
        using var r = new StreamReader(from.GetManifestResourceStream(file) ?? throw new FileNotFoundException($"{file} is not embedded in {from.GetName().Name}"));
        return r.ReadToEnd();
    }

    public static byte[] Bytes(Action<BinaryWriter> write)
    {
        using var m = new MemoryStream();
        using (var w = new BinaryWriter(m)) write(w);
        return m.ToArray();
    }
}
