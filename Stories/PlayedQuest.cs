using System.Numerics;

namespace Stories;

/// <summary>A place that the map gives a name. Stop: in the lane before it. Front: of what stands there. Eye: across the road, from where all of that is in view.</summary>
public sealed record QuestPlace(string Name, Vector2 Stop, Vector2 Front, Vector2 Eye);

/// <summary>One row of a quest, for the action that is made from it. Find: a place by its name, or a FormatException.</summary>
public sealed record QuestRow(QuestPlace? At, string Who, string Details, Func<string, QuestPlace> Find)
{
    /// <summary>The place of the point.</summary>
    public QuestPlace Place => At ?? throw new FormatException("this needs a place: write its name in the column place, here or in a row above");
    /// <summary>"2", seconds of 0 to 60.</summary>
    public static float Seconds(string text) => float.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, out float s) && s is >= 0 and <= 60 ? s : throw new FormatException($"'{text}' is no number of seconds from 0 to 60");
}

/// <summary>
/// One thing that happens in a quest. A new kind is a class with a constructor that takes a QuestRow and throws a FormatException when a cell is wrong, and a line with its word in the list of kinds
/// (QuestActions.Kinds here, or SceneActions.Kinds for what the game does). What it changes in the world it gives back through Story.Undo.
/// </summary>
public abstract class QuestAction
{
    /// <summary>Its row is reached.</summary>
    public virtual void Begin(Story story) { }
    /// <summary>Its row is passed over, because the quest begins at a later point: what it would have left behind is there, and nothing is shown or waited for.
    /// An action that only shows something or takes time does nothing here.</summary>
    public virtual void Pass(Story story) => Begin(story);
    /// <summary>Every frame from then on. True: the next row.</summary>
    public virtual bool Step(Story story, float seconds) => true;
    /// <summary>Where the player's car is once its row is over, when the row says so.</summary>
    public virtual QuestPlace? CarAt => null;
    /// <summary>The player drives meanwhile. Otherwise the car stands, and the keys only go on with a talk.</summary>
    public virtual bool Drives => false;
}

/// <summary>What makes the player drive a part of the quest again. It holds from its row to the end of its point, as long as the player drives.</summary>
public abstract class QuestWatch : QuestAction
{
    /// <summary>Every frame of driving. True: it has happened.</summary>
    public abstract bool Failed(Story story, float seconds);
    /// <summary>What happens then, before the point of this row begins again.</summary>
    public abstract QuestAction[] Then { get; }
}

/// <summary>What happens beside a drive without ending it, such as a line that somebody says on the way. It holds from its row to the end of its point, as long as the player drives.</summary>
public abstract class QuestBeside : QuestAction
{
    /// <summary>Every frame of driving.</summary>
    public abstract void Driving(Story story, float seconds);
}

/// <summary>A file of quests/: its rows, one after the other.</summary>
public sealed partial record PlayedQuest(Quest Quest, (string Point, QuestAction Action)[] Rows)
{
    /// <summary>The quest that begins when it ends, or "".</summary>
    public string Next => (Rows[^1].Action as QuestActions.End)?.Next ?? "";

    /// <summary>It lies in wait, see QuestActions.Open. Null: it is there from the beginning.</summary>
    public QuestActions.Open? Opens => Rows.Length > 1 ? Rows[1].Action as QuestActions.Open : null;

    /// <summary>Who speaks in it, in which mood, and in which row of the spreadsheet.</summary>
    public IEnumerable<(int Row, string Speaker, string Mood)> Said => Rows.SelectMany((r, i) => r.Action is QuestActions.Refuse no ? [(Lines[i], no.Says.Face.Speaker, no.Says.Face.Mood)] : r.Action is QuestActions.SayOnce once ? [(Lines[i], once.Says.Face.Speaker, once.Says.Face.Mood)] : r.Action is QuestActions.SayOfHour hour ? [(Lines[i], hour.Face.Speaker, hour.Face.Mood)] : r.Action is QuestActions.OnTheWay way ? [(Lines[i], way.Face.Speaker, way.Face.Mood)] : (r.Action is QuestWatch watch ? watch.Then : [r.Action]).OfType<QuestActions.Say>().Select(s => (Lines[i], s.Face.Speaker, s.Face.Mood)));

    /// <summary>The row of the spreadsheet that each of Rows is, from 1.</summary>
    public int[] Lines { get; init; } = [];

    static readonly string[] Columns = ["point", "place", "action", "who", "details"];

    /// <summary>The conditions of a row that has some: open, refuse, say once and end if.</summary>
    public static QuestTerms? TermsOf(QuestAction action) => action switch { QuestActions.Open open => open.Terms, QuestActions.Refuse no => no.Terms, QuestActions.SayOnce once => once.Terms, QuestActions.EndIf end => end.Terms, _ => null };

    /// <summary>Adds these files to the book, or throws one FormatException that lists every mistake with its file and row.</summary>
    public static void Read(StoryBook book, IEnumerable<(string Name, string Text)> files, IReadOnlyDictionary<string, Func<QuestRow, QuestAction>> kinds, IReadOnlyDictionary<string, QuestPlace> places)
    {
        var mistakes = new List<string>();
        var ends = new List<(string File, int Row, string Next)>();
        foreach (var (file, text) in files)
        {
            void Wrong(int row, string what) => mistakes.Add($"{file}, row {row}: {what}");
            (int Number, string[] Cells)[] table;
            try { table = Csv.Read(text).ToArray(); }
            catch (FormatException e) { mistakes.Add($"{file}, {e.Message}"); continue; }
            var head = table[0].Cells.Select(c => c.ToLowerInvariant()).ToArray();
            if (Columns.FirstOrDefault(c => !head.Contains(c)) is { } missing) { Wrong(1, $"there is no column {missing}: the first row is {string.Join(",", Columns)}"); continue; }

            QuestPlace Find(string name) => places.TryGetValue(name, out var p) ? p : throw new FormatException($"{NoPlace} '{name}' on any map");
            var nowhere = new List<(string Name, int Row)>();                  // places that no map has: one line for each, whatever the number of rows that name them or stand below them
            var name = Path.GetFileNameWithoutExtension(file);
            var rows = new List<(string Point, QuestAction Action)>();
            var lines = new List<int>();
            var makes = new List<Func<(QuestPlace At, string Name), QuestAction>?>();
            var customers = new List<(QuestPlace At, string Name)>();
            int namesPay = 0;
            bool toCustomer = false;                                           // the place of the rows from here on
            var points = new HashSet<string>();
            QuestPlace? at = null;
            var (point, first, last) = ("", 0, 1);
            foreach (var (number, cells) in table.Skip(1))
            {
                if (cells.All(c => c == "") || cells.First(c => c != "").StartsWith('#')) continue;        // a comment
                string Cell(string column) => cells.ElementAtOrDefault(Array.IndexOf(head, column)) ?? "";
                last = number;
                if (Cell("point") is { Length: > 0 } next && next != point && !points.Add(point = next)) Wrong(number, $"there is another point {next} above: give this one its own name");
                if (point == "") { Wrong(number, "the first point needs a name"); point = "?"; }
                try
                {
                    if (Cell("place") is { Length: > 0 } cell) toCustomer = cell == CustomerName;
                    if (!toCustomer && Cell("place") is { Length: > 0 } where && (at = places.GetValueOrDefault(where)) == null)
                    {
                        nowhere.Add((where, number));
                        at = new(where, default, default, default);             // the rows below it are read as if it were there
                    }
                    var word = Cell("action");
                    if (!kinds.TryGetValue(word, out var kind)) throw new FormatException($"'{word}' is no action: write {string.Join(", ", kinds.Keys)}");
                    string who = Cell("who"), details = Cell("details");
                    if (details.Contains(Story.PayName)) namesPay = number;
                    Func<(QuestPlace At, string Name), QuestAction>? make = null;
                    if (toCustomer || who.Contains(CustomerName) || details.Contains(CustomerName))
                    {
                        if (customers.Count == 0) throw new FormatException($"{CustomerName} is nobody yet: rows with the action customer come above this one");
                        var (there, place) = (toCustomer, at);
                        make = c => kind(new(there ? c.At : place, Named(who, c.Name, true), Named(details, c.Name), Find));
                        foreach (var c in customers.Skip(1)) make(c);          // what doesn't fit for one of them is a mistake too
                    }
                    var action = make?.Invoke(customers[0]) ?? kind(new(at, who, details, Find));
                    if (action is QuestActions.Customer customer)
                    {
                        if (makes.Exists(m => m != null)) throw new FormatException($"the rows with the action customer come above all that name {CustomerName}");
                        if (customers.Exists(c => c.Name == customer.Is.Name)) throw new FormatException($"there is another customer '{customer.Is.Name}'");
                        customers.Add(customer.Is);
                    }
                    if (action is QuestActions.Pay { ByWay: true } && !rows.Exists(r => r.Action is QuestActions.Drive)) throw new FormatException("no drive comes above it that it could pay by: write the yen alone, as 1500");
                    if (action is QuestActions.Tip && (rows.Count == 0 || rows[^1].Action is not QuestActions.Pay { ByMinute: true })) throw new FormatException("a tip is the row right below a row pay with by the minute");
                    if (action is QuestActions.Start && rows.Count > 0) throw new FormatException("start is there twice, or below something else: it is the first row");
                    if (rows.Count > 0 && rows[^1].Action is QuestActions.End) throw new FormatException("nothing comes after end");
                    if (action is QuestActions.Open && rows.Count != 1) throw new FormatException("open is the row right below start");
                    if (rows.Count == 0) first = number;
                    rows.Add((point, action));
                    lines.Add(number);
                    makes.Add(make);
                }
                catch (FormatException e) { Wrong(number, e.Message); }
            }
            foreach (var gone in nowhere.GroupBy(n => n.Name))
                mistakes.Add($"{file}, row {string.Join(", ", gone.Select(n => n.Row))}: {NoPlace} '{gone.Key}' on any map");
            if (namesPay > 0 && !rows.Exists(r => r.Action is QuestActions.Pay)) Wrong(namesPay, $"{Story.PayName} is nothing here: the quest has no row with the action pay");
            for (int i = 0; i < rows.Count; i++)
                if (rows[i].Action is QuestActions.SayInTime && !rows.Skip(i + 1).Any(r => r.Action is QuestActions.Tip)) Wrong(lines[i], "nothing is in time here: no row with the action tip comes below it");
            for (int i = 0; i < rows.Count; i++)
                if (rows[i].Action is QuestBeside && !rows.Skip(i + 1).TakeWhile(r => r.Point == rows[i].Point).Any(r => r.Action is QuestActions.Drive))
                    Wrong(lines[i], "no drive comes below it in its point: it stands above the drive that it is said on, as fail does");
            if (rows.Count == 0) { Wrong(2, "nothing happens in this quest"); continue; }
            if (rows[0].Action is not QuestActions.Start start) { Wrong(first, "a quest begins with the action start"); continue; }
            if (rows[^1].Action is QuestActions.End { Next.Length: > 0 } end) ends.Add((file, last, end.Next));
            for (int i = 0; i < rows.Count; i++) if (rows[i].Action is QuestActions.EndIf { Next.Length: > 0 } early) ends.Add((file, lines[i], early.Next));
            if (rows[^1].Action is not QuestActions.End) Wrong(last, "a quest ends with the action end");
            var quest = new Quest(name, start.Title) { Steps = StepsOf(rows.Select(r => r.Action)) };
            if (book.Quests.Exists(q => q.Name == name)) Wrong(1, $"there is another quest {name}: give the file another name");
            book.Quests.Add(quest);
            book.Played.Add(new(quest, rows.ToArray()) { Lines = [.. lines], Makes = [.. makes] });
        }
        foreach (var (file, row, next) in ends)
            if (!files.Any(f => Path.GetFileNameWithoutExtension(f.Name) == next)) mistakes.Add($"{file}, row {row}: there is no quest '{next}' that could begin at the end: write {string.Join(", ", files.Select(f => Path.GetFileNameWithoutExtension(f.Name)))}, or nothing");
        var names = files.Select(f => Path.GetFileNameWithoutExtension(f.Name)).ToList();
        var waits = book.Played.Where(q => q.Opens != null && names.Contains(q.Quest.Name)).ToList();
        string Row(PlayedQuest q) => $"{files.First(f => Path.GetFileNameWithoutExtension(f.Name) == q.Quest.Name).Name}, row {q.Lines[1]}";
        foreach (var q in waits)
            foreach (var after in q.Opens!.After.Where(a => !names.Contains(a))) mistakes.Add($"{Row(q)}: there is no quest '{after}' that it could come after: write {string.Join(", ", names)}");
        foreach (var q in waits.Where(q => q.Opens!.WithoutAsking && !q.Rows.TakeWhile(r => !r.Action.Drives).Any(r => r.Action is QuestActions.Say or QuestActions.SayOneOf)))
            mistakes.Add($"{Row(q)}: it begins without asking, and nobody says why: write a row say above its first drive");
        foreach (var q in book.Played.Where(q => names.Contains(q.Quest.Name)))
            for (int i = 0; i < q.Rows.Length; i++)
                if (q.Rows[i].Action is QuestActions.SayOfHour && (book.ShopOf(q.Quest.Name) is not { Hours: not null } shop ? "no spot with hours plays this quest, and the moments of the day are worked out from its hours: write 'plays " + q.Quest.Name + "' and 'hours 6:00 to 19:00' below a spot of talks/"
                    : JobMoments.Day(shop.Hours.Value).Select(d => d.Moment).Append(JobMoments.Last).Append(JobMoments.Closed).Where(m => book.LinesOf(shop, m) == null).ToList() is { Count: > 0 } none ? $"{(shop.Lines == null ? $"the bucket {JobMoments.Shared} has" : $"the buckets {shop.Lines} and {JobMoments.Shared} have")} no line for {string.Join(", ", none)}, and a load at that time would get none: write a block 'lines {JobMoments.Shared}' in talks/ with a row such as '{none[0]}: ...' for each" : null) is { } wrong)
                    mistakes.Add($"{files.First(f => Path.GetFileNameWithoutExtension(f.Name) == q.Quest.Name).Name}, row {q.Lines[i]}: {wrong}");
        var again = book.Played.Where(q => q.Opens is { EveryTime: true }).Select(q => q.Quest.Name).ToList();
        foreach (var q in book.Played.Where(q => names.Contains(q.Quest.Name)))
            for (int i = 0; i < q.Rows.Length; i++)
                foreach (var counted in (TermsOf(q.Rows[i].Action)?.Counted ?? []).Where(c => !again.Contains(c)))
                    mistakes.Add($"{files.First(f => Path.GetFileNameWithoutExtension(f.Name) == q.Quest.Name).Name}, row {q.Lines[i]}: there is no quest '{counted}' whose times it could count: {(again.Count > 0 ? $"write one that opens every time: {string.Join(", ", again)}" : "no quest here opens every time")}");
        var can = names.Where(n => !waits.Exists(q => q.Quest.Name == n)).ToHashSet();                // those that never wait can always be played
        while (waits.Find(q => !can.Contains(q.Quest.Name) && q.Opens!.After.All(can.Contains)) is { } next) can.Add(next.Quest.Name);
        foreach (var q in waits.Where(q => !can.Contains(q.Quest.Name) && q.Opens!.After.All(names.Contains)))
            mistakes.Add($"{Row(q)}: this quest can never open: it comes after {string.Join(" and ", q.Opens!.After.Where(a => !can.Contains(a)))}, which can't be finished before it");
        if (mistakes.Exists(m => m.Contains(NoPlace))) mistakes.Add("  a place is a name that a line 'place <name> on <road> at <position> <side>' in the plan of a town gives. \"citycli talk --places <town> --text\" lists those of a town");
        if (mistakes.Count > 0) throw new FormatException(string.Join('\n', mistakes));
    }

    /// <summary>How the line of a place that no map has begins, after its file and rows.</summary>
    public const string NoPlace = "there is no place";
}
