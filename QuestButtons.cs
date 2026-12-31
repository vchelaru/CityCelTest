namespace CityCelTest;

/// <summary>The list of all quests with the gamepad.</summary>
public sealed partial class StoryView
{
    bool _buttons;
    /// <summary>For tests.</summary>
    internal string Foot => _list.Foot.Text!;

    /// <summary>The gamepad was used last, so the words name its buttons.</summary>
    public bool Buttons
    {
        get => _buttons;
        set
        {
            if (!value && _buttons && Lists) FillList();
            _buttons = value;
            if (value && Lists) _list.Foot.Text = _list.Foot.Text!.Replace("W, S:", "D-pad:").Replace("Enter:", "A:").Replace("J:", "B:");
        }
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
