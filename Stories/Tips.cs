namespace Stories;

/// <summary>
/// What a delivery that arrives in time pays on top, shops.txt: Percent of its pay, when its drive took at most Times the seconds of its way at MinutePay.Kmh and Seconds more.
/// The seconds are those of the drive itself, as a row "on the way | after 20" counts them: they stand still in a pause and have nothing to do with the hour of the day.
/// </summary>
public readonly record struct TipPay(int Percent, double Times, int Seconds)
{
    /// <summary>The seconds that a delivery of so many meters may take, rounded up to whole tens.</summary>
    public int Within(float meters) => (int)Math.Ceiling((Times * (meters * 36 / (MinutePay.Kmh * 10)) + Seconds) / 10) * 10;

    /// <summary>On top of such a pay, in whole tens of yen.</summary>
    public long Of(long pay) => (long)Math.Round(pay * Percent / 100.0 / 10, MidpointRounding.AwayFromZero) * 10;
}

public static partial class QuestActions
{
    /// <summary>
    /// details: "in time". The row right below a row "pay | by the minute": when the drive that it pays took no longer than TipPay allows, the player gets the tip as well.
    /// Too late, nothing happens and nothing is said.
    /// </summary>
    public sealed class Tip : QuestAction
    {
        public Tip(QuestRow row)
        {
            if (row.Details != "in time") throw new FormatException($"'{row.Details}' is no tip: write in time");
        }

        public override void Begin(Story story) => story.GiveTip();
        public override void Pass(Story story) { }
    }

    /// <summary>As say one of, beside such rows of the customer: after a drive that earns its tip one of these is said in their place, and after any other drive none of them.</summary>
    internal sealed class SayInTime(QuestRow row) : SayOneOf(row);
}

public sealed partial class Story
{
    /// <summary>What a row "tip | in time" pays by, as shops.txt has it now.</summary>
    public Func<TipPay> Tip { get; init; } = () => default;
    /// <summary>The player gets so many yen as a tip, on top of what Pays gave.</summary>
    public Action<long> Tips { get; init; } = _ => { };

    float _driven;                                          // seconds of the drive of now, or of the one that just ended
    (long Yen, int Within)? _tip;                           // what that drive can earn on top, until its row "tip"

    /// <summary>What a quest adds to this row "pay" of it for a drive in time, and the seconds that the drive may take. Null: no row "tip" stands below it.</summary>
    public (long Yen, int Within)? TipOf(PlayedQuest quest, QuestActions.Pay pay)
    {
        if (quest.Rows.ElementAtOrDefault(Array.FindIndex(quest.Rows, r => r.Action == pay) + 1).Action is not QuestActions.Tip) return null;
        var (_, yen, meters, _, _) = PaysOf(quest).First(p => p.Pay == pay);
        return (Tip().Of(yen), Tip().Within(meters));
    }

    /// <summary>A drive begins: its clock starts, and it is known what it can earn on top.</summary>
    void Time()
    {
        var ahead = Playing!.Rows.Skip(_row + 1).Select(r => r.Action).TakeWhile(a => !a.Drives).ToList();
        int tip = ahead.FindIndex(a => a is QuestActions.Tip);
        (_driven, _tip) = (0, tip > 0 ? TipOf(Playing, (QuestActions.Pay)ahead[tip - 1]) : null);
    }

    /// <summary>The tip that the drive of now, or the one that just ended, still earns: its yen, the seconds that it has, and how many of them are left. Null: it earns none, or is too late for it.</summary>
    public (long Yen, int Within, float Left)? Tipped => Playing != null && _failed == null && _tip is { } tip && _driven <= tip.Within ? (tip.Yen, tip.Within, tip.Within - _driven) : null;

    internal void GiveTip()
    {
        if (Tipped is { } tip)
        {
            if (Closing) Gained += tip.Yen;
            Tips(tip.Yen);
        }
        _tip = null;
    }

    /// <summary>A row "say one of" isn't said this time: one for a drive in time after any other drive, and the customer's usual one when a row for a drive in time stands beside it and the drive was in time.</summary>
    internal bool Unsaid(QuestActions.SayOneOf row)
    {
        if (row is QuestActions.SayInTime) return Tipped == null;
        bool Beside(int at) => at >= 0 && at < Playing!.Rows.Length && Playing.Rows[at] is (var point, QuestActions.SayInTime) && point == Playing.Rows[_row].Point;
        return Tipped != null && _failed == null && (Beside(_row - 1) || Beside(_row + 1));
    }

    /// <summary>Seconds as a clock says them, a begun one as a whole: "6:00", "0:07".</summary>
    public static string Clock(double seconds) => $"{(int)Math.Ceiling(seconds) / 60}:{(int)Math.Ceiling(seconds) % 60:00}";
}
