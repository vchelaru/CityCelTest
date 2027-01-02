using CityCelTest;
using Xunit;
using static CityCelTest.DialLayout;

public class DialLayoutTests
{
    /// <summary>Every scale a car can have: the fastest from 40 to 400 km/h, a redline from 3000 to 12000, the gas, and those of the plane.</summary>
    public static IEnumerable<object[]> Dials()
    {
        for (int top = 40; top <= 400; top += 20) yield return [$"speed {top}"];
        for (int red = 3000; red <= 12000; red += 500) yield return [$"revs {red}"];
        foreach (string other in new[] { "gas", "power", "plane speed", "height" }) yield return [other];
    }

    static Dial Of(string name) => name == "height" ? Height() : name.Split(' ') is var p && p[0] == "speed" ? Speed(int.Parse(p[1])) : p[0] == "revs" ? Revs(int.Parse(p[1])) : name == "plane speed" ? Speed(0, true) : Gas(name == "power");

    /// <summary>The numbers stood by the middle of their text at one radius: 100 reached the tick beside it, 4 the one above it, and the red arc of the gas ran into the E.</summary>
    [Theory, MemberData(nameof(Dials))]
    public void Text_on_a_dial_keeps_its_gap_to_ticks_arc_hub_rim_and_other_text(string name)
    {
        var d = Of(name);
        const float Off = .05f;
        var wrong = new List<string>();
        void Is(bool fine, FormattableString what) { if (!fine) wrong.Add(FormattableString.Invariant(what)); }
        (float X, float Y) At(float angle, float r) => (d.Middle + MathF.Cos(angle * MathF.PI / 180) * r, d.Middle - MathF.Sin(angle * MathF.PI / 180) * r);
        Assert.Equal(Gap * MathF.Max(d.Scale, .75f), d.Gap);
        var words = d.Numbers.Append(d.Label).ToArray();
        foreach (var w in words)
        {
            foreach (var t in d.Ticks)
            {
                float least = float.MaxValue;
                for (float r = t.Inner; r <= t.Outer; r += .25f)
                    for (float side = -t.Wide / 2; side <= t.Wide / 2; side += .25f)       // across it: its end is straight
                    {
                        var (x, y) = At(t.Angle, r);
                        var (sx, sy) = At(t.Angle + 90, side);
                        least = MathF.Min(least, w.Ink.Away(x + sx - d.Middle, y + sy - d.Middle));
                    }
                Is(least >= d.Gap - Off, $"{w.Text} is {least:0.0} from the tick at {t.Angle:0}°");
            }
            if (d.Red is { } red)
            {
                float least = float.MaxValue;
                for (float a = red.Start; a <= red.Start + red.Sweep; a += .25f)
                    for (float r = red.Inner; r <= red.Outer; r += .25f) least = MathF.Min(least, w.Ink.Away(At(a, r).X, At(a, r).Y));
                Is(least >= d.Gap - Off, $"{w.Text} is {least:0.0} from the red arc");
            }
            Is(d.Face - w.Ink.Far(d.Middle, d.Middle) >= d.Gap - Off, $"{w.Text} is {d.Face - w.Ink.Far(d.Middle, d.Middle):0.0} from the rim");
            Is(w.Ink.Away(d.Middle, d.Middle) - d.Hub >= d.Gap - Off, $"{w.Text} is {w.Ink.Away(d.Middle, d.Middle) - d.Hub:0.0} from the hub");
            foreach (var o in words)
                if (o != w) Is(w.Ink.Away(o.Ink) >= d.Gap - Off, $"{w.Text} is {w.Ink.Away(o.Ink):0.0} from {o.Text}");
        }
        if (name == "gas") foreach (var n in d.Numbers) Is(d.Lamp.Away(n.Ink) >= d.Gap - 1 - Off, $"the lamp is {d.Lamp.Away(n.Ink):0.0} from {n.Text}");
        if (d.Window is { } window) foreach (var n in d.Numbers) Is(window.Away(n.Ink) >= d.Gap - Off, $"{n.Text} is {window.Away(n.Ink):0.0} from the window of the digits");
        if (d.Window == null) foreach (var n in d.Numbers.Where(n => n.Text.Length < (d.Scale < 1 ? 2 : 3))) Is(n.Ink.Away(d.Middle, d.Middle) > d.Needle, $"the needle of {d.Needle:0.0} reaches {n.Text} at {n.Ink.Away(d.Middle, d.Middle):0.0}");
        if (d.Red is { } arc) Is(arc.Sweep >= 10, $"only {arc.Sweep:0}° are left of the red arc");
        Is(d.Ticks.Max(t => t.Angle) == From && MathF.Abs(d.Ticks.Min(t => t.Angle) - (From - Sweep)) < .01f || name is "gas" or "power" or "height", $"the ticks go from {d.Ticks.Max(t => t.Angle):0}° to {d.Ticks.Min(t => t.Angle):0}°");
        Assert.True(wrong.Count == 0, $"{name}: {string.Join("; ", wrong)}");
    }
}
