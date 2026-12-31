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

    /// <summary>LB opens and closes the list, B closes it, and A shows the marked quest while driving. Whether it was for the list.</summary>
    public bool Push(PadPress push)
    {
        if (push.LB && !Talks) List(!Lists);
        else if (!Lists) return false;
        else if (push.B) List(false);
        else if (push.Down != 0) ListMove(push.Down);
        else if (push.A) Follow();
        else return false;
        return true;
    }
}
