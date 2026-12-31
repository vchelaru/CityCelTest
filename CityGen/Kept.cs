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
    /// <summary>When set, only what follows from this text is kept: that of the real land, where others are made beside it.</summary>
    public static string? Only { get; set; }
    /// <summary>The files that were not there or not up to date in this run.</summary>
    public static readonly List<string> Made = new();

    /// <summary>What a file holds. from: everything that it follows from.</summary>
    public static byte[] Get(string name, IEnumerable<string> from, Func<byte[]> make) =>
        Folder is not { } folder || Only is { } only && !from.Any(f => f.Contains(only)) ? make() : Get(folder, name, from, make);

    /// <summary>The same in this folder. Several threads and programs may read and write one file at once: each sees a whole one, the old or the new.</summary>
    public static byte[] Get(string folder, string name, IEnumerable<string> from, Func<byte[]> make)
    {
        var hash = Hash(from);
        if (Known(folder, name, hash) is { } known) return known;
        var made = make();
        lock (Made) Made.Add(name);
        Put(folder, name, hash, made);
        return made;
    }

    public static byte[] Hash(IEnumerable<string> from) => SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('\0', from).Replace("\r", "")));

    /// <summary>What the file holds, if it was made from what this hash is of. Null otherwise.</summary>
    public static byte[]? Known(string folder, string name, byte[] hash) => Read(Path.Combine(folder, name + ".bin")) is { } known && known.AsSpan().StartsWith(hash) ? known[hash.Length..] : null;

    public static void Put(string folder, string name, byte[] hash, byte[] made)
    {
        var path = Path.Combine(folder, name + ".bin");
        var fresh = Path.Combine(folder, $"{name}.{Guid.NewGuid():N}.tmp");
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(fresh, [.. hash, .. made]);
            File.Move(fresh, path, true);
        }
        catch (Exception e) when (e is UnauthorizedAccessException or IOException)            // Windows, while another one has it open or puts its own there: that one's stays. Or the disk is full
        {
            try { File.Delete(fresh); } catch (Exception f) when (f is UnauthorizedAccessException or IOException) { }
        }
    }

    /// <summary>Lets others put a new file in the place of this one meanwhile, which Windows would refuse them.</summary>
    static byte[]? Read(string path)
    {
        if (!File.Exists(path)) return null;
        try { return ReadAll(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }              // it went in this moment
    }
    static byte[] ReadAll(string path)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var all = new byte[file.Length];
        file.ReadExactly(all);
        return all;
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
