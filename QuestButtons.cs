namespace CityCelTest;

/// <summary>The list of all quests with the gamepad.</summary>
public sealed partial class StoryView
{
    bool _named;                                                                // the buttons, below the list
    /// <summary>For tests.</summary>
    internal string Foot => _list.Foot.Text!;

    /// <summary>The words below the list name the buttons of the gamepad, or the keys.</summary>
    public void NameButtons(bool on)
    {
        if (!Lists) return;
        if (_named && !on) FillList();
        _named = on;
        if (on) _list.Foot.Text = _list.Foot.Text!.Replace("W, S:", "D-pad:").Replace("Enter:", "A:").Replace("J:", "B:");
    }

    /// <summary>Up on the D-pad opens the list, where it then moves the mark, B closes it, and A shows the marked quest while driving. Whether it was for the list.</summary>
    public bool Push(PadPress push)
    {
        if (push.Up && !Talks && !Lists) List(true);
        else if (!Lists) return false;
        else if (push.B) List(false);
        else if (push.Down != 0) ListMove(push.Down);
        else if (push.A) Follow();
        else return false;
        return true;
    }
}
