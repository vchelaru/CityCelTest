using System.Globalization;
using System.Numerics;
using System.Text;
using CityCelTest;
using CityGen;

namespace CityCli.Commands;

/// <summary>Looks at a recorded drive: what happened in it, its steps, and whether the physics of today does the same again.</summary>
static class SessionCommand
{
    const int Around = 10, Listed = 10;
    static string Text(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("session", argv, 0, 1, "replay?", "around");
        CityFiles.FindRoot();
        var all = SessionLog.All(SessionLog.Folder);
        var path = args.Positional.FirstOrDefault() ?? all.FirstOrDefault()?.FullName ?? throw new CliError($"there are no recordings in {SessionLog.Folder}: play the game to make one");
        if (args.Get("around") is { } around) return (Lines(path, around, args), 0);
        var session = Session.Read(path);
        if (session.Steps.Count == 0) return ($"{path}\nno steps in it yet", 0);
        if (args.Get("replay") != null) return Replay(path, session);

        var steps = session.Steps;
        var text = new StringBuilder($"{path}\n{session.Header}\n");
        string last = session.Events[^1].Kind;
        text.Append(Text($"{steps.Count} steps, {steps.Count * CarPhysics.Car.Step:F1} s of driving, {(last == "end" ? "ended by leaving the game" : last == "crash" ? "ended by a crash, see out/crashes" : "still running, or stopped without leaving the game")}\n"));
        var top = steps.MaxBy(s => s.Motion.Velocity.Length());
        text.Append(Text($"top speed {top.Motion.Velocity.Length() * 3.6f:F1} km/h at step {top.Number}\n"));
        text.Append($"driven: {string.Join(", then ", Driven(session))}\n");
        var slow = session.Events.Where(e => e.Kind == "slow").OrderByDescending(e => float.Parse(e.Value("ms")!, CultureInfo.InvariantCulture)).ToList();
        if (slow.Count > 0) text.Append($"slow frames: {slow.Count}{(slow.Count > Listed ? $", the worst {Listed} are among the events" : "")}\n");
        var others = slow.Skip(Listed).ToHashSet(ReferenceEqualityComparer.Instance);
        text.Append("events:\n");
        foreach (var e in session.Events.Where((e, i) => !Moves(session.Events, i) && !others.Contains(e))) text.Append(Text($"  step {e.Step}, {(e.Step - 1) * CarPhysics.Car.Step:F2} s: {e.Text}{(e.Files.Count > 0 ? $" ({string.Join(", ", e.Files.Select(f => f.Name))})" : "")}{(Late(e) ? "   LATE: over 100 ms after the hit" : "")}\n"));
        text.Append(Moments(session, steps));
        if (args.Positional.Count == 0 && all.Length > 1) text.Append($"\nother recordings, the last one first: {string.Join(", ", all.Skip(1).Select(f => f.Name))}");
        return (text.ToString().TrimEnd(), 0);
    }

    /// <summary>While a slider is dragged, only where it ends: the same thing changes again within half a second.</summary>
    static bool Moves(List<Session.Event> all, int i)
    {
        if (all[i].Kind is not ("wind" or "sky" or "haze")) return false;
        for (int k = i + 1; k < all.Count && all[k].Step - all[i].Step <= 60; k++)
            if (all[k].Kind == all[i].Kind) return true;
        return false;
    }

    /// <summary>The damage was seen too long after the hit.</summary>
    static bool Late(Session.Event e) => e.Kind == "bent" && float.Parse(e.Value("after")!, CultureInfo.InvariantCulture) > 100;

    /// <summary>The files of the cars, in order.</summary>
    internal static IEnumerable<string> Driven(Session session)
    {
        string last = "";
        foreach (var e in session.Events.Where(e => e.Kind == "car"))
            if (e.Files[1].Name != last) yield return Text($"{last = e.Files[1].Name} from step {e.Step}");
    }

    static string Moments(Session session, IReadOnlyList<SessionStep> steps)
    {
        var playground = new Playground(Playground.InCity);
        var country = new Countryside(Countryside.InCity);
        var region = CityFiles.Read(session.Events.Last(e => e.Kind == "city").Files.ToArray(), playground, country);
        var moments = SessionMoments.Find(steps, session.Events, new World(region, playground, country));
        if (moments.Count == 0) return "no suspicious moments";
        return $"{moments.Count} suspicious moment{(moments.Count == 1 ? "" : "s")}, worst first{(moments.Count > Listed ? $", the first {Listed}" : "")}:\n" + string.Join("\n", moments.Take(Listed).Select(m =>
        {
            var s = m[0].Step;
            return Text($"  step {s.Number}, {s.Number * CarPhysics.Car.Step:F2} s, at {s.InWorld.X:F2},{s.InWorld.Y:F2},{s.Height:F2}{Place(region, s)}\n")
                + string.Join("\n", m.Select(f => $"    {f.Text}{(f.Step.Number != s.Number ? $", at step {f.Step.Number}" : "")}"));
        }));
    }

    static string Place(Region region, SessionStep s)
    {
        if (!float.IsFinite(s.InWorld.X + s.InWorld.Y)) return "";
        if (ZMark.Spot(new(s.InWorld.X, s.InWorld.Y, 0), region) is { Length: > 0 } spot) return spot;
        for (int i = 0; i < region.Plan.Hubs.Count; i++)
            if (region.Plan.Hubs[i] is var hub && region.Hubs[i].Bounds.Contains(s.InWorld.X, s.InWorld.Y)) return Text($", {hub.Name}, in its own coordinates {s.InWorld.X - hub.X:F2},{s.InWorld.Y - hub.Y:F2}");
        return "";
    }

    static (string, int) Replay(string path, Session session)
    {
        var playground = new Playground(Playground.InCity);
        var country = new Countryside(Countryside.InCity);
        var again = session.Replay(files => new World(CityFiles.Read(files.ToArray(), playground, country), playground, country)).ToList();
        int first = Enumerable.Range(0, again.Count).FirstOrDefault(i => !again[i].Same(session.Steps[i]), -1);
        if (first < 0) return ($"{path}\nthe replay is exact: all {again.Count} steps are the same", 0);
        static string Line(SessionStep s) { var bytes = new byte[2048]; return Encoding.UTF8.GetString(bytes, 0, s.Write(bytes)).TrimEnd(); }
        return ($"{path}\n{session.Header}\nthe replay differs from step {session.Steps[first].Number} on, of {again.Count}\nrecorded: {Line(session.Steps[first])}\nreplayed: {Line(again[first])}\nin the replay: {Moments(session, again)}", 1);
    }

    /// <summary>The lines of the file, as they are.</summary>
    static string Lines(string path, string around, Arguments args)
    {
        var ends = around.Split('-');
        if (ends.Length > 2 || !ends.All(e => int.TryParse(e, NumberStyles.None, CultureInfo.InvariantCulture, out _))) throw args.Wrong("--around takes a step, or the first and the last one as 900-960");
        int from = int.Parse(ends[0], CultureInfo.InvariantCulture), to = int.Parse(ends[^1], CultureInfo.InvariantCulture);
        if (ends.Length == 1) (from, to) = (from - Around, to + Around);
        using var file = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
        var lines = new List<string>();
        while (file.ReadLine() is { } line)
            if (int.TryParse(line.Split(' ')[0], NumberStyles.None, CultureInfo.InvariantCulture, out int step) && step >= from && step <= to) lines.Add(line);
        return lines.Count == 0 ? $"no steps from {from} to {to}" : string.Join("\n", lines);
    }
}
