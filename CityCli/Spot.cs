using System.Globalization;
using CityCelTest;
using CityGen;
using Microsoft.Xna.Framework;

namespace CityCli;

/// <summary>A place to take a picture from, written with the names in the plan. Works out where the car or the camera goes.</summary>
static class Spot
{
    static readonly Dictionary<string, (double X, double Y)> Ways = new() { ["north"] = (0, 1), ["south"] = (0, -1), ["east"] = (1, 0), ["west"] = (-1, 0) };

    public static CityRuns.Shot Read(string text, Region region)
    {
        var w = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (w.Length > 0 && w[0] == "map")
        {
            if (w.Length == 1) return new("", "", 0, 0, 0, Map: true);
            if (w.Length == 3 && w[1] == "wide" && double.TryParse(w[2], NumberStyles.Float, CultureInfo.InvariantCulture, out double wide) && wide > 0) return new("", "", 0, 0, 0, Map: true, Wide: wide);
            var place = w.Length == 3 && w[1] == "click" ? w[2].Split(',').Select(n => float.TryParse(n, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : float.NaN).ToArray() : [];
            if (place.Length != 2 || !place.All(float.IsFinite)) throw new CliError($"'{text}': write it as map, or map click <x,y>, or map wide <meters>");
            return new("", "", 0, 0, 0, Click: new(place[0], place[1]));
        }
        bool above = w.Length >= 2 && w[^2] == "from" && w[^1] == "above";
        if (above) w = w[..^2];
        const string shape = "write a spot as <hub>.<road> at <position> <north|south|east|west> [from above] (on a road that bends <ahead|back|left|right>, as it is written in city.txt), or <freeway> at <meters> toward <hub> [from above], or <hub> from above, or <hub> eye <x,y,height> to <x,y,height>, or land <x,y> <degrees>";
        CliError Bad(string m) => new($"'{text}': {m}");
        double Number(string s) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : throw Bad($"'{s}' is not a number");
        if (w.Length == 0) throw Bad(shape);
        if (w[0] == "land")
        {
            var at = w.Length == 3 ? w[1].Split(',').Select(Number).ToArray() : [];
            return at.Length == 2 && !above ? new("", "", (float)at[0], (float)at[1], (float)Number(w[2])) : throw Bad("write it as land <x,y> <degrees>, 0 to the east and 90 to the north");
        }
        var plan = region.Plan;
        var names = w[0].Split('.');
        int h = plan.Hubs.FindIndex(p => p.Name == names[0]);
        string hubs = string.Join(", ", plan.Hubs.Select(p => p.Name));

        if (names.Length == 1 && region.Freeways.Find(f => f.Plan.Name == names[0]) is { } f)
        {
            string from = f.Plan.From.Hub.Name, to = f.Plan.To.Hub.Name;
            if (w.Length != 5 || w[1] != "at" || w[3] != "toward") throw Bad($"write it as {names[0]} at <meters from {from}> toward <{from}|{to}> [from above]");
            double s = Number(w[2]);
            if (s < 0 || s > f.Line.Length) throw Bad($"{names[0]} is {f.Line.Length:0} m long, counted from {from}");
            bool on = w[4] == to || (w[4] == from ? false : throw Bad($"{names[0]} joins {from} and {to}, so it doesn't lead toward '{w[4]}'"));
            var d = f.Line.Way(s);
            if (!on) d = (-d.X, -d.Y);
            double off = f.Lane(1, s);
            var (x, y) = f.Line.At(s, on ? off : -off);
            if (!above) return Drive(x, y, d);
            var over = Above(x, y, d);
            return Up(over, OverLand.Above(region, f.Z(s), over.Eye!.Value, over.Target));
        }
        if (names.Length == 1 && region.Rails.Find(r => r.Plan.Name == names[0]) is { } rail)
        {
            if (w.Length is 3 or 4 && w[1] == "at" && (w.Length == 3 || w[3] == "back"))
            {
                double s = Number(w[2]);
                if (s < 0 || s > rail.Length) throw Bad($"{names[0]} is {rail.Length:0} m long");
                int on = w.Length == 3 ? 1 : -1;
                var d = rail.Line.Way(s);
                d = (d.X * on, d.Y * on);
                // on the track that trains take this way
                var (eyeX, eyeY, eyeZ) = rail.At(s - 6 * on, on);
                var (toX, toY, toZ) = rail.At(s + 30 * on, on);
                if (!above) return From(eyeX, eyeY, eyeZ + 3.2, toX, toY, toZ + 1.5);
                var (mx, my, mz) = rail.At(s, 0);
                var over = Above(mx, my, d);
                return Up(over, OverLand.Above(region, mz, over.Eye!.Value, over.Target));
            }
            if (rail.Times is not { } times) throw Bad($"{names[0]} has no trains: give its line trains=local");
            if (w.Length != 5 || w[1] != "train" || w[3] != "at" || !int.TryParse(w[2], out int n) || n < 1 || n > times.Trains.Count || above) throw Bad($"write it as {names[0]} at <meters> [back] [from above], or {names[0]} train <1 to {times.Trains.Count}> at <seconds>");
            // from before it, on its left, a little higher than it is
            double seconds = Number(w[4]), half = times.Trains[n - 1].Kind.Length / 2;
            var (mid, _, dir) = times.At(n - 1, seconds);
            double from = mid + dir * (half + 22), to = mid + dir * (half - 20), aside = rail.Over.Kind(rail.Within(from)) is "tunnel" ? 1.5 : region.Hubs.Exists(h => rail.Line.At(rail.Within(from)) is var (fx, fy) && h.Bounds.Contains(fx, fy)) ? 1.9 : 7;
            var (ex, ey) = rail.Line.At(rail.Within(from), dir * (aside + rail.Aside(from)));
            var (tx, ty, tz) = rail.At(to, dir);
            return From(ex, ey, rail.Over.At(rail.Within(from)).Z + (aside < 2 ? 3 : 5), tx, ty, tz + 1.5) with { Trains = seconds };
        }
        if (h >= 0 && (w.Length == 5 || w.Length == 7 && w[5] == "at") && w[1] == "eye" && w[3] == "to")
        {
            double[] Three(string s) => s.Split(',').Select(Number).ToArray() is { Length: 3 } p ? p : throw Bad($"'{s}' is not a place with a height, like 60,-14,9");
            var (eye, to) = (Three(w[2]), Three(w[4]));
            return From(eye[0] + plan.Hubs[h].X, eye[1] + plan.Hubs[h].Y, eye[2], to[0] + plan.Hubs[h].X, to[1] + plan.Hubs[h].Y, to[2]) with { Trains = w.Length == 7 ? Number(w[6]) : null };
        }
        if (names.Length > 2) throw Bad(shape);
        if (h < 0) throw Bad($"there is no hub{(names.Length == 1 ? " or freeway" : "")} '{names[0]}'. Hubs: {hubs}. Freeways: {string.Join(", ", plan.Freeways.Select(p => p.Name))}");
        var hub = plan.Hubs[h];
        if (names.Length == 1)
        {
            if (!above || w.Length != 1) throw Bad($"name a road too, as in {hub.Name}.{hub.Roads[0].Name}, or write '{hub.Name} from above'");
            var b = region.Hubs[h].Bounds;
            double x = (b.X0 + b.X1) / 2, y = (b.Y0 + b.Y1) / 2, far = Math.Max(b.X1 - b.X0, (b.Y1 - b.Y0) * 1.4) * .7;
            return Up(From(x, y - far * .75, far * .75, x, y, 0), hub.Rise);
        }
        var road = hub.Roads.Find(r => r.Name == names[1]) ?? throw Bad($"{hub.Name} has no road '{names[1]}'. Its roads: {string.Join(", ", hub.Roads.Select(r => r.Name))}");
        if (w.Length != 4 || w[1] != "at") throw Bad(shape);
        double u = Number(w[2]);
        if (u < road.A || u > road.B) throw Bad($"{road.Name} runs from {road.A:0.#} to {road.B:0.#}");
        var ahead = road.Way(u);
        var ways = road.Course == null ? Ways : new() { ["ahead"] = ahead, ["back"] = (-ahead.X, -ahead.Y), ["left"] = (-ahead.Y, ahead.X), ["right"] = (ahead.Y, -ahead.X) };
        if (!ways.TryGetValue(w[3], out var way)) throw Bad($"'{w[3]}' is not one of: {string.Join(", ", ways.Keys)}{(road.Course == null ? "" : $", since {road.Name} bends or runs at an angle")}");
        var (cx, cy) = road.At(u, 0);
        (cx, cy) = (cx + hub.X, cy + hub.Y);
        double Along(double x, double y) => (x - cx) * ahead.X + (y - cy) * ahead.Y;
        double z = hub.Rise + (region.Hubs[h].Relief?.At(cx, cy) ?? 0);
        if (above) return Up(Above(cx, cy, way), z);
        if (road.Course == null ? road.Vertical == (way.X == 0) : w[3] is "ahead" or "back")
        {
            double lane = road.Class switch { "main" => 3, "avenue" => 5.3, "street" => 1.7, "quiet" or "old" => 1.25, _ => 0 };          // on the left
            return Drive(cx - way.Y * lane, cy + way.X * lane, way);
        }
        // across the road: from the back of one sidewalk, at the middle of the building on the other side
        double Off(Piece p) => (p.X - cx) * way.X + (p.Y - cy) * way.Y - road.Half;
        double Beside(Piece p) => Math.Max(0, Math.Abs(Along(p.X, p.Y)) - Catalog.Width(p.Name) / 2);
        // the one that a lot line puts there, and otherwise the closest
        var there = region.Hubs[h].Sections.SelectMany(s => s.Pieces.Select(p => (Piece: p, Ordered: s.Order is { } o && o.Road.Name == road.Name && o.At == u)))
            .Where(b => Catalog.IsBuilding(b.Piece.Name) && Off(b.Piece) is > 0 and < 30 && (b.Ordered || Beside(b.Piece) < 4))
            .OrderBy(b => b.Ordered ? 0 : 1).ThenBy(b => Beside(b.Piece)).ThenBy(b => Off(b.Piece)).Select(b => b.Piece).FirstOrDefault();
        if (there != null && Along(there.X, there.Y) is var by) (cx, cy) = (cx + ahead.X * by, cy + ahead.Y * by);
        double back = road.Half + road.Walk - .3;
        // a tree or a pole on this sidewalk would hide everything: then from the edge of the road, in front of it
        bool InFront(Piece p) => Off(p) + road.Half is var off && off < -road.Half && off > -back - 2.5 && Math.Abs(Along(p.X, p.Y)) < 2.5;
        if (region.Hubs[h].Pieces.Any(p => Catalog.Kind(p.Name) is "tree" or "pole" or "light" or "vending" or "lantern" or "arch" && InFront(p))) back = road.Half - .4;
        return Up(From(cx - way.X * back, cy - way.Y * back, 1.7, cx + way.X * back, cy + way.Y * back, 4.2), z);

        static CityRuns.Shot Up(CityRuns.Shot s, double z) => s with { Eye = s.Eye + new Vector3(0, 0, (float)z), Target = s.Target + new Vector3(0, 0, (float)z) };
    }

    /// <summary>Where a car is and which way it drives, as Read takes it.</summary>
    public static string Name(Region region, System.Numerics.Vector2 at, float heading)
    {
        static string Text(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
        var (sin, cos) = Math.SinCos(heading);
        var words = ZMark.Spot(new(at.X, at.Y, 0), region).TrimStart(',', ' ').Split(' ');           // the road, "at", the position and a side
        if (words.Length < 4) return Text($"land {at.X:0},{at.Y:0} {MathHelper.ToDegrees(MathF.IEEERemainder(heading, MathF.Tau)):0}");
        if (region.Freeways.Find(f => f.Plan.Name == words[0]) is { } freeway && words[3] == "toward")
        {
            freeway.Line.Locate(at.X, at.Y, out var s, out _);
            var d = freeway.Line.Way(s);
            return $"{words[0]} at {words[2]} toward {(d.X * cos + d.Y * sin > 0 ? freeway.Plan.To : freeway.Plan.From).Hub.Name}";
        }
        var names = words[0].Split('.');
        var hub = region.Plan.Hubs.Find(h => h.Name == names[0])!;
        var road = hub.Roads.Find(r => r.Name == names[1])!;
        if (road.Course != null && road.Locate(at.X - hub.X, at.Y - hub.Y, out double u, out _) && road.Way(u) is var (wx, wy)) return $"{words[0]} at {words[2]} {(wx * cos + wy * sin > 0 ? "ahead" : "back")}";
        bool vertical = road.Vertical;
        return $"{words[0]} at {words[2]} {Ways.MaxBy(w => vertical == (w.Value.X == 0) ? w.Value.X * cos + w.Value.Y * sin : -2).Key}";
    }

    static CityRuns.Shot Drive(double x, double y, (double X, double Y) way) => new("", "", (float)x, (float)y, MathHelper.ToDegrees((float)Math.Atan2(way.Y, way.X)));
    static CityRuns.Shot From(double x, double y, double z, double toX, double toY, double toZ) => new("", "", 0, 0, 0, Eye: new((float)x, (float)y, (float)z), Target: new((float)toX, (float)toY, (float)toZ));
    static CityRuns.Shot Above(double x, double y, (double X, double Y) way) => From(x - way.X * 42, y - way.Y * 42, 38, x + way.X * 6, y + way.Y * 6, 0);
}
