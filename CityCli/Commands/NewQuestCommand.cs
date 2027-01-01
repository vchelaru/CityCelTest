using CityCelTest;
using CityGen;
using Stories;

namespace CityCli.Commands;

static class NewQuestCommand
{
    public static (string, int) Run(string[] argv)
    {
        var args = new Arguments("new-quest", argv, 3, int.MaxValue);
        City.Open();
        var (name, places) = (args.Positional[0], args.Positional.Skip(1).ToArray());
        if (name.Length is 0 or > 20 || !char.IsAsciiLetterLower(name[0]) || !name.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '_'))
            throw new CliError($"'{name}' can't be the name of a quest: use at most 20 small letters a to z, digits and _, such as first_delivery");
        var texts = CityFiles.CityTexts();
        var hubs = RegionPlan.Read(texts[0].Text, [], CityFiles.Sections(texts)).Hubs;
        if (places.FirstOrDefault(p => !hubs.Exists(h => h.Places.Exists(known => known.Name == p))) is { } unknown)
            throw new CliError($"there is no place '{unknown}' on any map. \"citycli talk --places <town> --text\" lists the places of a town. Towns with places: {string.Join(", ", hubs.Where(h => h.Places.Count > 0).Select(h => h.Name))}");
        var file = Path.Combine(CityFiles.Root, "quests", name + ".csv");
        if (File.Exists(file)) throw new CliError($"{file} is there already. Edit it, or use another name.");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var text = QuestDraft.Write(name, places);
        File.WriteAllText(file, text);
        var rows = text.TrimEnd('\n').Split('\n');
        return ($"""
            {file}
            {string.Join('\n', rows.Select((r, i) => $"{i + 1,3}  {r}"))}
            It plays as it is: "citycli talk {name} --dir out/{name}" for the sheet with every screen. In the game, Story Mode of the title screen plays the first quest that wasn't played to its end.
            The car stands at {places[0]}, and a failure starts its own drive over. Still to write, and "citycli talk" names them until they are: the title in row 2, and the lines in rows {string.Join(", ", QuestDraft.Unwritten(text).Skip(1))}.
            Who says a line goes into the column who, as Dad or Dad (worried). The goals of the drives are only the names of the places.
            """, 0);
    }
}
