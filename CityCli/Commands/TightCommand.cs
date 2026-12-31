using CityCelTest;
using CityGen;

namespace CityCli.Commands;

static class TightCommand
{
    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("tight", argv, 1, 1, "plan");
        City.Open(args.Get("plan"));
        var name = args.Positional[0].Split('.');
        var (hub, _, wrong) = City.Part(name[0]);
        if (wrong != null) throw args.Wrong(wrong);
        var mistakes = City.Town(hub!, out var alone);
        if (alone == null) throw new CliError(string.Join("\n", mistakes.Select(m => City.Text(m))));
        var plan = alone.Plan.Hubs[0];
        var roads = name.Length == 1 ? Tight.Roads(plan).ToList() : plan.Roads.Where(r => r.Name == name[1]).ToList();
        if (name.Length > 1 && roads.Count == 0) throw args.Wrong($"{hub} has no road '{name[1]}'. Its narrow ones: {string.Join(", ", Tight.Roads(plan).Select(r => r.Name))}");
        if (roads.Find(r => r.Half > 1.5) is { } wide) throw args.Wrong($"{wide.Name} has two lanes, and \"check {hub} --town-only\" looks at those. This is for narrow roads and alleys");
        if (roads.Count == 0) return ($"{hub} has no narrow roads", 0);
        Blender.Export(CityFiles.ToExport(alone.Hubs[0].Pieces.Select(p => p.Name).Distinct()));

        var (shapes, car) = (new Shapes(), City.Car().Values);
        var text = new List<string>();
        bool close = false;
        foreach (var r in roads)
        {
            var told = Tight.Worst(plan, alone.Hubs[0], r, shapes, car);
            text.AddRange(told.Select(s => s.Line(plan)));
            close |= told[0].Left < Tight.Least;
        }
        return ($"cm left beside the {car.Name.Replace('_', ' ')} in the middle of the road. A lane needs {Tight.Least * 100:0}:\n{string.Join("\n", text)}", close ? 1 : 0);
    }
}
