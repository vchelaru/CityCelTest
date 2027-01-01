namespace Stories;

/// <summary>An action that has the player type or choose something. What: such as "name".</summary>
public interface IAsks
{
    string What { get; }
}

/// <summary>What a quest should have so that a player understands it, which isn't a mistake of its file. The rules are in the make-quest skill, "The shape of a quest".</summary>
public static class QuestShape
{
    /// <summary>One line for each quest that starts a drive before anybody spoke, that ends without a last line or a next quest, that reaches a place by driving where nothing is said before the next drive, or that asks what a screen before already asked. inOrder: StoryBook.InOrder.</summary>
    public static IEnumerable<string> Look(IEnumerable<PlayedQuest> inOrder)
    {
        var asked = new Dictionary<string, string>();                      // what was asked, and where, in the quests that lead into each other
        PlayedQuest? before = null;
        foreach (var q in inOrder)
        {
            string file = $"quests/{q.Quest.Name}.csv";
            if (before?.Next != q.Quest.Name) asked.Clear();
            before = q;
            int drive = Array.FindIndex(q.Rows, r => r.Action is QuestActions.Drive), last = Array.FindLastIndex(q.Rows, r => r.Action is QuestActions.Drive);
            if (drive >= 0 && !q.Rows.Take(drive).Any(r => r.Action is QuestActions.Say))
                yield return $"{file}, row {q.Lines[drive]}: the first drive begins before anybody has said where it goes and why";
            if (q.Next == "" && !q.Rows.Skip(last + 1).Any(r => r.Action is QuestActions.Say))
                yield return $"{file}, row {q.Lines[^1]}: it ends {(last >= 0 ? "right after a drive" : "with nothing said")}, and no quest follows: a last line says what the player can do now";
            for (int i = drive, next; i >= 0 && i < last; i = next)           // the last drive is the line above, or the next quest speaks
            {
                next = Array.FindIndex(q.Rows, i + 1, r => r.Action is QuestActions.Drive);
                if (!q.Rows[(i + 1)..next].Any(r => r.Action is QuestActions.Say))
                    yield return $"{file}, row {q.Lines[i]}: the drive ends and the next begins in row {q.Lines[next]} with nothing said: a line on arriving says that this is the place and what comes next (say without who is a note)";
            }
            for (int i = 0; i < q.Rows.Length; i++)
                if (q.Rows[i].Action is IAsks asks && !asked.TryAdd(asks.What, $"{file}, row {q.Lines[i]}"))
                    yield return $"{file}, row {q.Lines[i]}: asks the {asks.What} again, after {asked[asks.What]}: one thing is asked once";
        }
    }
}
