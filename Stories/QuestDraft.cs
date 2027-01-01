namespace Stories;

/// <summary>A new quest that plays before anybody has written a line of it, and the rows of a quest that nobody has written yet.</summary>
public static class QuestDraft
{
    /// <summary>Stands where a title or a line belongs.</summary>
    public const string ToWrite = "(to write)";

    /// <summary>The file of a quest that begins with the car at the first place and has a drive to each of the others, one after the other: every row that the game needs, and ToWrite in place of every line.</summary>
    public static string Write(string name, IReadOnlyList<string> places)
    {
        var rows = new List<string> { "point,place,action,who,details", $"begin,{places[0]},start,,{name} {ToWrite}", ",,car,,", $",,say,,{ToWrite}" };
        var points = new HashSet<string>();
        string Point(string wanted) => Enumerable.Range(1, places.Count).Select(i => i == 1 ? wanted : $"{wanted}_{i}").First(points.Add);
        for (int i = 1; i < places.Count; i++)
        {
            rows.Add($"{Point("to_" + places[i])},{places[i]},fail,,hit over 5: {ToWrite}");
            rows.Add($",,fail,,off the way over 100: {ToWrite}");
            rows.Add($",,drive,,Drive to {places[i].Replace('_', ' ')}");
            rows.Add($"{Point("at_" + places[i])},,say,,{ToWrite}");
        }
        rows.Add(",,end,,");
        return string.Join('\n', rows) + "\n";
    }

    /// <summary>The rows of a quest's file, from 1, that still have ToWrite in a cell.</summary>
    public static int[] Unwritten(string text)
    {
        try { return [.. Csv.Read(text).Where(r => r.Cells.Any(c => c.Contains(ToWrite))).Select(r => r.Number)]; }
        catch (FormatException) { return []; }                              // a mistake of the file, which reading it as a quest names
    }
}
