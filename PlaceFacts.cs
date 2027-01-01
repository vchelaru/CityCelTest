using System.Numerics;
using CarPhysics;
using CityGen;
using Stories;

namespace CityCelTest;

/// <summary>
/// What the city knows of a place that a quest can name, for the sheet of "citycli talk --places": its section, its street, what is built there, and whether a car can stand in its stop.
/// Building: the type of what stands behind the street front there, or of the lot that the plan orders there when that is more than one building (farm) or none (yard), or null when nothing does within Deep. Back: how far behind the front its wall or its land begins.
/// Blocked: what is in the stop, or null when a car can stand there. Car: where the game puts a car for this place, which is the free spot in a lane closest to the stop.
/// </summary>
public sealed record PlaceFact(QuestPlace Place, string Town, string Section, string File, string Street, double At, string Side, string? Building, double Back, string? Blocked, (Vector2 Position, float Heading) Car)
{
    /// <summary>How far from the stop the game puts the car.</summary>
    public float Away => Vector2.Distance(Car.Position, Place.Stop);
}

/// <summary>No graphics.</summary>
public static class PlaceFacts
{
    /// <summary>So far behind the street front a building still counts as the one of the place, in m. The camera of a place looks 3 m behind the front.</summary>
    public const double Deep = 15;

    /// <summary>The places of a town, or of one section of it, in the order of their sections and lines. section "": those of city.txt.</summary>
    public static List<PlaceFact> Of(Region region, World world, CarValues car, string town, string? section = null)
    {
        int hub = region.Plan.Hubs.FindIndex(h => h.Name == town);
        var (plan, layout) = (region.Plan.Hubs[hub], region.Hubs[hub]);
        var stand = layout.Sections.SelectMany(Stands).ToArray();
        var solid = layout.Pieces.SelectMany(p => p.Solids().Select(s => (p.Name, Plot: s))).ToArray();
        var named = StoryPlaces.Named(plan).ToArray();
        var all = new List<PlaceFact>();
        foreach (var (p, i) in plan.Places.Select((p, i) => (p, i)).Where(p => section == null || p.p.Line.Section == section).OrderBy(p => p.p.Line))
        {
            var r = p.Road;
            (string Type, double Back)? built = null;
            for (double back = 0; back <= Deep && built == null; back += .5)
            {
                var (x, y) = r.At(p.At, p.Side * (r.Front + back));
                foreach (var (type, plot) in stand)
                    if (plot.Contains(plan.X + x, plan.Y + y)) { built = (type, back); break; }
            }
            var ((ax, ay), (bx, by)) = (r.At(p.At - .5, 0), r.At(p.At + .5, 0));
            float heading = MathF.Atan2((float)(by - ay), (float)(bx - ax));
            string? blocked = LaneSpots.Taken(world, car, named[i].Stop, heading) switch
            {
                null => null,
                LaneSpots.Solid => In(solid, car, named[i].Stop, heading) is { } thing ? $"a {thing} stands in the stop" : "something solid stands in the stop",
                var why => $"the stop {why}",
            };
            all.Add(new(named[i], plan.Name, p.Line.Section, p.Line.File == "" ? "city.txt" : p.Line.File.Replace('\\', '/'), r.Name, p.At, CityBuilder.SideName(r, p.Side), built?.Type, built?.Back ?? 0, blocked,
                LaneSpots.Nearest(region, world, car, named[i].Stop)));
        }
        return all;
    }

    /// <summary>The building that stands at a place, for a quest that lights it: its model and where that stands, which is what the picture knows a house by. Null: none within Deep behind the street front.</summary>
    public static (string Model, Vector2 At)? House(Region region, QuestPlace place)
    {
        Vector2 back = Vector2.Normalize(place.Front - place.Stop), front = place.Front - back * 3;                    // Front is 3 m behind the street front, see StoryPlaces.Named
        var near = region.Hubs.SelectMany(h => h.Pieces).Where(p => Catalog.IsBuilding(p.Name) && Vector2.Distance(new((float)p.X, (float)p.Y), place.Front) < 80).Select(p => (Piece: p, Plot: p.ToPlot(Catalog.Footprint(p.Name)))).ToArray();
        for (float deep = 0; deep <= Deep; deep += .5f)
            foreach (var (piece, plot) in near)
                if (front + back * deep is var at && plot.Contains(at.X, at.Y)) return (piece.Name, new((float)piece.X, (float)piece.Y));
        return null;
    }

    /// <summary>What counts as built in a part of the town: its buildings and the land of its landmark. A lot that the plan orders and that is no single building, such as a farm with its house and storehouse beside an open yard, or a yard with containers only: its land is what is built there.</summary>
    static IEnumerable<(string Type, Plot Plot)> Stands(Layout.Section s)
    {
        if (s is { Order: { } order, Land: { } lot } && !s.Pieces.Exists(p => Catalog.IsBuilding(p.Name) && p.Name.StartsWith(order.Type.Split('_')[0]))) return [(order.Type, lot)];
        return s.Pieces.Where(p => Catalog.IsBuilding(p.Name)).Select(p => (Type(p.Name), p.ToPlot(Catalog.Footprint(p.Name)))).Concat(s is { Landmark: { } m, Land: { } land } ? [(m.Type, land)] : []);
    }

    /// <summary>As a person calls it: the type of the plan, without the numbers of the model.</summary>
    static string Type(string piece) => Catalog.OwnType(piece) != null ? piece : Catalog.Kind(piece) switch { "home" => "house", "rowhome" => "townhouse", var kind => kind };

    /// <summary>The piece of the town that reaches into a car there, or null when it is something else, such as a fence or a railing.</summary>
    static string? In((string Name, Plot Plot)[] solid, CarValues car, Vector2 at, float heading)
    {
        Vector2 ahead = new(MathF.Cos(heading), MathF.Sin(heading));
        float radius = car.Width / 2 + LaneSpots.Room, reach = car.Length / 2 - car.Width / 2;
        foreach (var (name, plot) in solid)
            for (int i = -4; i <= 4; i++)
                if (at + ahead * (reach * i / 4) is var p && plot.Grow(radius).Contains(p.X, p.Y)) return name is "car" or "taxi" or "truck" ? $"parked {name}" : Catalog.OwnType(name) != null ? name : Catalog.Kind(name);
        return null;
    }
}
