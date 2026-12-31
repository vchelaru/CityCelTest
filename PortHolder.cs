using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace CityCelTest;

/// <summary>A program that has a UDP port, as far as the system tells it to anybody. Started and Command are null where it doesn't.</summary>
public sealed record PortHolder(int Id, string Name, DateTime? Started, string? Command)
{
    /// <summary>Started by itself or with "dotnet CityCelTest.dll".</summary>
    public bool IsGame => Name == "CityCelTest" || Command?.Contains("CityCelTest.dll", StringComparison.OrdinalIgnoreCase) == true;
    public bool IsHidden => IsGame && Command?.Split(' ', '"').Contains("--hidden") == true;

    /// <summary>Takes up to a few seconds on a Mac, so not for the thread that draws. Without a holder, Unknown says why.</summary>
    public static (PortHolder? Holder, string? Unknown) Find(IPEndPoint at)
    {
        try
        {
            if ((OperatingSystem.IsWindows() ? InTable(at) : FromLsof(Ask(File.Exists("/usr/sbin/lsof") ? "/usr/sbin/lsof" : "lsof", $"+c 0 -nP -iUDP:{at.Port} -F pcn"), at.Port)) is not { } found)
                return (null, OperatingSystem.IsWindows() ? "no program in the UDP table has it" : "lsof names no program of this user that has it");
            string name = found.Name;
            DateTime? started = null;
            string? command = null;
            try
            {
                using var process = Process.GetProcessById(found.Id);
                name = process.ProcessName;
                started = process.StartTime;
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception) { }       // over by now, or another user's
            try { command = OperatingSystem.IsWindows() ? CommandOf(found.Id) : Ask("ps", $"-ww -o command= -p {found.Id}").Trim(); }
            catch (Exception e) when (e is TimeoutException or System.ComponentModel.Win32Exception) { }
            return (new(found.Id, name, started, string.IsNullOrEmpty(command) ? null : command), null);
        }
        catch (Exception e) { return (null, $"{e.GetType().Name}: {e.Message}"); }                    // whatever it is, the recording says it
    }

    /// <summary>What "lsof -F pcn" prints: a line with p and the number of the process, one with c and its name, then for each of its sockets f and n, its address and perhaps "->" and the other end.</summary>
    public static (int Id, string Name)? FromLsof(string text, int port)
    {
        var (id, name) = (0, "");
        foreach (var line in text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            if (line[0] == 'p') (id, name) = (int.Parse(line.AsSpan(1), CultureInfo.InvariantCulture), "");
            else if (line[0] == 'c') name = line[1..];
            else if (line[0] == 'n' && line[1..].Split("->")[0].EndsWith($":{port}")) return (id, name);
        return null;
    }

    static string Ask(string program, string args)
    {
        using var process = Process.Start(new ProcessStartInfo(program, args) { RedirectStandardOutput = true, RedirectStandardError = true })!;
        process.ErrorDataReceived += (_, _) => { };
        process.BeginErrorReadLine();
        var text = process.StandardOutput.ReadToEndAsync();
        if (text.Wait(3000)) return text.Result;
        process.Kill();
        throw new TimeoutException($"{program} took over 3 s");
    }

    // ------------------------------------------------------------ Windows
    [DllImport("iphlpapi.dll")] static extern int GetExtendedUdpTable(IntPtr table, ref int size, bool sorted, int family, int kind, int reserved);
    [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(int access, bool inherit, int id);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(IntPtr process, int kind, IntPtr into, int size, out int needed);

    /// <summary>The one at the same address first: Windows lets others have the same port at another one.</summary>
    static (int Id, string Name)? InTable(IPEndPoint at)
    {
        const int ipv4 = 2, withOwner = 1, tooSmall = 122, row = 12;
        int size = 0, error = GetExtendedUdpTable(0, ref size, false, ipv4, withOwner, 0);
        while (error == tooSmall)
        {
            var table = Marshal.AllocHGlobal(size += 50 * row);                                       // it may grow in between
            try
            {
                error = GetExtendedUdpTable(table, ref size, false, ipv4, withOwner, 0);
                if (error != 0) continue;
                var found = Enumerable.Range(0, Marshal.ReadInt32(table)).Select(i => table + 4 + i * row)
                    .Select(r => (Address: (uint)Marshal.ReadInt32(r), Port: (ushort)IPAddress.NetworkToHostOrder(Marshal.ReadInt16(r, 4)), Id: Marshal.ReadInt32(r, 8)))
                    .Where(r => r.Port == at.Port).OrderByDescending(r => new IPAddress(r.Address).Equals(at.Address)).ToArray();
                return found.Length > 0 ? (found[0].Id, "unknown") : null;
            }
            finally { Marshal.FreeHGlobal(table); }
        }
        throw new System.ComponentModel.Win32Exception(error);
    }

    static string? CommandOf(int id)
    {
        const int limited = 0x1000, commandLine = 60;
        var process = OpenProcess(limited, false, id);
        if (process == 0) return null;
        try
        {
            NtQueryInformationProcess(process, commandLine, 0, 0, out int size);
            if (size <= 0) return null;
            var into = Marshal.AllocHGlobal(size);
            try { return NtQueryInformationProcess(process, commandLine, into, size, out _) == 0 ? Marshal.PtrToStringUni(Marshal.ReadIntPtr(into, IntPtr.Size), (ushort)Marshal.ReadInt16(into) / 2) : null; }
            finally { Marshal.FreeHGlobal(into); }
        }
        finally { CloseHandle(process); }
    }
}

/// <summary>This computer can't host, because its port didn't open. Another thread looks for the program that has it.</summary>
public sealed class PortBlocked
{
    readonly IPEndPoint _at;
    readonly SocketException _error;
    readonly Task<(PortHolder? Holder, string? Unknown)> _looks;

    /// <summary>when: what the player did. log: gets the error at once, and the program when it is found.</summary>
    public PortBlocked(IPEndPoint at, SocketException error, string when, SessionLog? log)
    {
        (_at, _error) = (at, error);
        log?.Note($"host blocked when={when} port={at.Port} error={error.SocketErrorCode} code={error.ErrorCode} message={error.Message}");
        _looks = Task.Run(() =>
        {
            var (holder, unknown) = PortHolder.Find(at);
            log?.Note(HolderText(at.Port, holder, unknown));
            return (holder, unknown);
        });
    }

    public static string HolderText(int port, PortHolder? holder, string? unknown) => holder is not { } h ? $"port holder port={port} unknown={unknown}" : string.Create(CultureInfo.InvariantCulture,
        $"port holder port={port} id={h.Id} name={h.Name} started={(h.Started is { } s ? s.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture) : "unknown")} game={(h.IsGame ? "yes" : "no")} hidden={(h.IsHidden ? "yes" : "no")} command={h.Command?.ReplaceLineEndings(" ") ?? "unknown"}");

    public string Says => _looks.IsCompleted ? Text(_at.Port, _error, _looks.Result.Holder, DateTime.Now) : _error.SocketErrorCode == SocketError.AddressAlreadyInUse ? $"Port {_at.Port} is already in use. Looking for the program that has it..." : Text(_at.Port, _error, null, default);

    /// <summary>In plain words. Another program is only to blame when the port is in use.</summary>
    public static string Text(int port, SocketException error, PortHolder? holder, DateTime now)
    {
        if (error.SocketErrorCode != SocketError.AddressAlreadyInUse) return $"This computer cannot host now. Port {port} does not open: {error.Message.TrimEnd('.')} (error {error.ErrorCode}).";
        if (holder == null) return $"Port {port} is already in use. The program that has it could not be found.";
        var about = new[] { holder.IsHidden ? "hidden test" : null, holder.Started is { } s ? "started " + s.ToString(s.Date == now.Date ? "HH:mm" : "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : null }.Where(a => a != null).ToArray();
        return $"{(holder.IsGame ? "Another copy of the game" : holder.Name)} is already using port {port}{(about.Length > 0 ? $" ({string.Join(", ", about)})" : "")}.";
    }
}
