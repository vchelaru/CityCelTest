using Microsoft.Xna.Framework.Input;
using Stories;

namespace CityCelTest;

/// <summary>
/// The bed that a spot in talks/ opens: the player chooses the hour to wake up at, the picture fades out, the clock is at that hour, and the picture comes back with the car where the spot parks it.
/// The host has the clock of all who play together, so only the host sleeps, and the others see the hour change as with its keys.
/// </summary>
public sealed partial class CityGame
{
    const float FallsAsleep = .8f, WakesUp = 1.2f;                       // s that the picture takes to go and to come back
    SleepMenu _sleepMenu = null!;
    Spot? _bed;                                                          // whose panel is open, or where somebody sleeps
    int? _asleep;                                                        // the chosen hour, see Daylight.Sleep, while the picture goes
    bool _waking;                                                        // it is dark, and the car is on its way to where it parks

    internal SleepMenu SleepMenu => _sleepMenu;
    /// <summary>From the choice of the hour until the picture comes back: the car and the keys wait.</summary>
    internal bool Sleeps => _asleep != null || _waking;

    void GoToBed(Spot spot)
    {
        if (!OwnSky) { Notify("The host has the time and the weather"); return; }
        (_shop, _bed) = (StoryBook.Bed, spot);
        _sleepMenu.Show(_day.Hour, _scene.Palette);
    }

    bool InBed(KeyboardState keys, KeyboardState last)
    {
        _sleepMenu.Follow(_day.Hour);
        var order = _sleepMenu.Press(keys, last, _push);
        if (order == SleepMenu.Order.Sleep)
        {
            _asleep = _sleepMenu.Choice;
            (_darkTo, _darkIn) = (1, 1 / FallsAsleep);
        }
        if (order != SleepMenu.Order.None) LeaveShop();
        return true;
    }

    /// <summary>In every frame, but not in a pause.</summary>
    void StepSleep()
    {
        if (_asleep is { } choice && _dark == 1)
        {
            (_asleep, _waking) = (null, true);
            Slept(choice);
            if (_bed != null) _story.Use(_bed);
            if (_bed?.Parks is { } parks) BeginJump(Jump(parks));
        }
        else if (_waking && _jump == null && _held == 0)
        {
            (_waking, _bed) = (false, null);
            (_darkTo, _darkIn) = (0, 1 / WakesUp);
        }
    }

    /// <summary>The clock is at the hour of this choice, see Daylight.Sleep, and the weather is what the time until then makes of it: the clouds have gone with the wind, and the air has cleared or filled as the rain is.</summary>
    internal void Slept(int choice)
    {
        double from = _day.Hour, hours = Daylight.Sleep.Lasts(from, choice);
        float seconds = (float)_day.SecondsFor(hours);
        _day.Jump(Daylight.Sleep.Hour(from, choice));
        if (Daylight.Sleep.NextDay(from, choice)) _story.NewDay();             // what a shop counts by the day begins again, also after a sleep of 24 hours to the same hour
        _changing?.Slept(_day.Hour, Daylight.Sleep.NextDay(from, choice));
        if (_changing != null && Daylight.Sleep.NextDay(from, choice)) KeepDay();
        SkyAtOnce();                                                            // the weather of the hour of waking up: the picture is dark
        Sky.Step(seconds, _car.Wind);
        Haze.Weather(seconds, Falls, _cloudPlan!.Rain, Sky.Now.Hail ? _cloudPlan.Hail.Haze : 1);
        Session?.Note(FormattableString.Invariant($"sleep spot={_bed?.Name} from={from:F2} to={_day.Hour:F2} hours={hours:F2} seconds={seconds:F0} parks={_bed?.Parks is not null}"));
    }
}
