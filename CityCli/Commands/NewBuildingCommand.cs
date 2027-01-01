using CityCelTest;
using CityGen;

namespace CityCli.Commands;

static class NewBuildingCommand
{
    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("new-building", argv, 1, 1, "as");
        bool landmark = args.Get("as") is { } kind && (kind == "landmark" ? true : throw args.Wrong($"--as takes only landmark, not '{kind}'"));
        City.Open();
        var name = BuildingType.CheckName(args.Positional[0]);
        var files = new[] { ".txt", ".py" }.Select(e => (Path: Path.Combine(CityFiles.Buildings, name + e), Text: Template((landmark ? "landmark" : "building") + e).Replace("NAME", name))).ToArray();
        if (files.FirstOrDefault(f => File.Exists(f.Path)).Path is { } there) throw new CliError($"{there} is there already. Edit it, or use another name.");
        Directory.CreateDirectory(CityFiles.Buildings);
        try
        {
            foreach (var (path, text) in files) File.WriteAllText(path, text);
            Blender.Export(new[] { name });
        }
        catch
        {
            foreach (var (path, _) in files) File.Delete(path);
            throw;
        }
        return ($"""
            {files[0].Path}
            {files[1].Path}
            The model is exported: {(landmark ? "a clock tower on its own small square" : "a plain shop with two floors")}, to change into {name}.

            Next:
            1. Look at it by itself, in all its colors:
                 citycli show {name}
            2. Change its look in {name}.py, and its size and colors{(landmark ? ", its land and what stands on it" : "")} in {name}.txt. show exports it again after a change.
            3. Place one: add this line below a hub in city.txt. "citycli map <hub>" shows the roads and the positions along them.
                 {(landmark ? $"landmark {name} on <road> at <position> <north|south|east|west>" : $"lot on <road> at <position> <north|south|east|west> = {name}")}
            4. Look at it from across the road. The direction is the side it stands on.
                 citycli shot "<hub>.<road> at <position> <north|south|east|west>"
            """ + (landmark ? $"\n5. It has no sign on the map on M: a sign is only where the player can do something. If they can at {name}, write a spot in talks/ that opens\n   a place or starts a talk there, with \"action <what the player does there>\" and \"name <what the place is called>\"; talks/sample.txt says how." : ""), 0);
    }

    static string Template(string file)
    {
        using var reader = new StreamReader(typeof(NewBuildingCommand).Assembly.GetManifestResourceStream(file)!);
        return reader.ReadToEnd().ReplaceLineEndings("\n");
    }
}
