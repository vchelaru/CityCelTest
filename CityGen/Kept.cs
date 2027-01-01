using System.Collections.Concurrent;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace CityGen;

/// <summary>
/// Results that take long to make, in files that are committed. Beside them, hashes.txt has a line for each: its name, a hash of all that it was made from,
/// the source files that make it included, and a hash of the file. When the first has changed, the result is made again, and the file is written only if it differs.
/// So code that changes without changing a result changes a line of text, which git can merge, and no file that it can't.
/// Files outside of git, those of Get with a folder, begin with the hash of what they were made from instead: many programs write them at once.
/// </summary>
public static class Kept
{
    /// <summary>Null: nothing is kept.</summary>
    public static string? Folder { get; set; }
    /// <summary>When set, only what follows from this text is kept: that of the real land, where others are made beside it.</summary>
    public static string? Only { get; set; }
    /// <summary>False: the files are read, and what differs is made without writing it. For another plan than the city's own, whose files these are.</summary>
    public static bool Writes { get; set; } = true;
    /// <summary>The files that were not there or not up to date in this run.</summary>
    public static readonly List<string> Made = new();
    static readonly ConcurrentDictionary<string, byte[]> _used = new();
    /// <summary>A hash of what Folder gave the last time under this name, read or made. Null when nobody asked for it. The file may be another one by now.</summary>
    public static byte[]? Used(string name) => _used.GetValueOrDefault(name);

    /// <summary>What a file holds. from: everything that it follows from.</summary>
    public static byte[] Get(string name, IEnumerable<string> from, Func<byte[]> make)
    {
        if (Folder is not { } folder || Only is { } only && !from.Any(f => f.Contains(only))) return make();
        var (what, hash) = InList(folder, name, from, make, Writes);
        _used[name] = hash;
        return what;
    }

    /// <summary>In steps of .1 mm. Sines and the like differ in their last bits from one computer to another, and no committed file, nor the hash of what it was made from, may.</summary>
    public static double Even(double meters) => Math.Round(meters, 4) + 0.0;         // no -0

    /// <summary>What a file of a committed folder holds, and its hash. writes false: what differs is made without writing it.</summary>
    public static (byte[] What, byte[] Hash) InList(string folder, string name, IEnumerable<string> from, Func<byte[]> make, bool writes = true)
    {
        var hash = Convert.ToHexString(Hash(from));
        if (Listed(folder, name, hash) is { } known) return known;
        var what = make();
        var content = SHA256.HashData(what);
        if (writes)
            lock (Made)
            {
                Made.Add(name);
                List(folder, name, hash, what, content);
            }
        return (what, content);
    }

    /// <summary>The list of a folder that is committed: a line "name, hash of what it was made from, hash of the file" for each file.</summary>
    public const string Hashes = "hashes.txt";

    /// <summary>What the file holds and its hash, if the list says that it was made from this and the file is the one that the list means. A merge may leave several lines for a name.</summary>
    static (byte[] What, byte[] Hash)? Listed(string folder, string name, string from)
    {
        var lines = Lines(folder).Where(l => l.Length == 3 && l[0] == name && l[1] == from).ToArray();
        if (lines.Length == 0 || Read(Path.Combine(folder, name + ".bin")) is not { } what) return null;
        var hash = SHA256.HashData(what);
        return Array.Exists(lines, l => l[2] == Convert.ToHexString(hash)) ? (what, hash) : null;
    }

    static string[][] Lines(string folder) =>
        Read(Path.Combine(folder, Hashes)) is { } all ? [.. Encoding.UTF8.GetString(all).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim().Split(' '))] : [];

    /// <summary>Writes the file if it differs, and its line in place of all that the name had. Another program that writes the list at the same moment may lose one of the two lines, and that file is made again then.</summary>
    static void List(string folder, string name, string from, byte[] made, byte[] hash)
    {
        if (Read(Path.Combine(folder, name + ".bin")) is not { } old || !old.AsSpan().SequenceEqual(made)) Put(folder, name, [], made);
        var lines = Lines(folder).Where(l => l[0] != name).Append([name, from, Convert.ToHexString(hash)]).Select(l => string.Join(' ', l)).Distinct().Order(StringComparer.Ordinal);
        Replace(folder, Hashes, Encoding.UTF8.GetBytes(string.Concat(lines.Select(l => l + "\n"))));
    }

    /// <summary>The same in a folder outside of git, where each file begins with the hash of what it was made from. Several threads and programs may read and write one file at once: each sees a whole one, the old or the new.</summary>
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

    public static void Put(string folder, string name, byte[] hash, byte[] made) => Replace(folder, name + ".bin", [.. hash, .. made]);

    static void Replace(string folder, string file, byte[] all)
    {
        var path = Path.Combine(folder, file);
        var fresh = Path.Combine(folder, $"{file}.{Guid.NewGuid():N}.tmp");
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(fresh, all);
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
