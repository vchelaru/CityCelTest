using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using CityCelTest;
using Online;
using Xunit;

/// <summary>Who has the port that a game wants to be hosted at.</summary>
public class PortTests
{
    static readonly DateTime Now = new(2026, 12, 31, 9, 0, 0);
    static readonly SocketException InUse = new((int)SocketError.AddressAlreadyInUse);

    [Fact]
    public void Lsof_names_the_program_that_has_the_port_and_not_one_that_talks_to_it()
    {
        const string text = "p501\ncpython3.12\nf3\nn127.0.0.1:52011->127.0.0.1:47800\np7312\ncCityCelTest\nf81\nn*:51000\nf88\nn*:47800\n";
        Assert.Equal((7312, "CityCelTest"), PortHolder.FromLsof(text, 47800));
        Assert.Equal((501, "python3.12"), PortHolder.FromLsof(text, 52011));
        Assert.Null(PortHolder.FromLsof(text, 4780));
        Assert.Null(PortHolder.FromLsof("", 47800));
    }

    [Theory]
    [InlineData("dotnet", "dotnet F:\\bin\\CityCelTest.dll --together out 0 --hidden", "Another copy of the game is already using port 47800 (hidden test, started 08:31).")]
    [InlineData("CityCelTest", "/city/bin/Release/net10.0/CityCelTest", "Another copy of the game is already using port 47800 (started 08:31).")]
    [InlineData("other", "other --hidden", "other is already using port 47800 (started 08:31).")]
    public void The_window_names_the_program(string name, string command, string says) =>
        Assert.Equal(says, PortBlocked.Text(47800, InUse, new(7, name, Now.Date.AddMinutes(8 * 60 + 31), command), Now));

    [Fact]
    public void The_window_says_only_what_is_known()
    {
        Assert.Equal("other is already using port 47800.", PortBlocked.Text(47800, InUse, new(7, "other", null, null), Now));
        Assert.Equal("Port 47800 is already in use. The program that has it could not be found.", PortBlocked.Text(47800, InUse, null, Now));
        // another error is nobody's fault, whoever has the port
        var denied = new SocketException((int)SocketError.AccessDenied);
        var says = PortBlocked.Text(47800, denied, new(7, "CityCelTest", Now, null), Now);
        Assert.Contains($"error {denied.ErrorCode}", says);
        Assert.DoesNotContain("game", says);
        Assert.Equal("port holder port=47800 unknown=lsof took over 3 s", PortBlocked.HolderText(47800, null, "lsof took over 3 s"));
    }

    [Fact]
    public void The_recording_and_the_window_name_the_program_that_has_the_port()
    {
        var folder = Directory.CreateTempSubdirectory("port").FullName;
        try
        {
            using var held = new UdpWire(new(IPAddress.Loopback, 0));
            var at = new IPEndPoint(IPAddress.Loopback, held.Port);
            var error = Assert.Throws<SocketException>(() => new UdpWire(at));
            using var me = Process.GetCurrentProcess();
            string path;
            using (var log = new SessionLog(folder))
            {
                path = log.Path;
                var blocked = new PortBlocked(at, error, "chosen", log);
                Assert.True(SpinWait.SpinUntil(() => !blocked.Says.Contains("Looking"), 8000));
                Assert.StartsWith($"{me.ProcessName} is already using port {at.Port} (started ", blocked.Says);
            }
            var lines = File.ReadAllLines(path);
            Assert.Contains(lines, l => l.Contains($"! host blocked when=chosen port={at.Port} error=AddressAlreadyInUse code={error.ErrorCode} message={error.Message}"));
            var holder = Assert.Single(lines, l => l.Contains("! port holder"));
            Assert.Contains($"port={at.Port} id={me.Id} name={me.ProcessName} started={me.StartTime:yyyy-MM-ddTHH:mm:ss} game=no hidden=no command=", holder);
            Assert.DoesNotContain("command=unknown", holder);
        }
        finally { Directory.Delete(folder, true); }
    }
}
