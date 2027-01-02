using Flat = System.Numerics.Vector2;

namespace CityCelTest;

/// <summary>
/// The weather that changes by itself: WeatherPlan says what the sky is on this day at this hour, and a chaser moves the sky there without a jump.
/// A quest holds it while it plays, and so does whatever else sets the sky (a slider of the panels on K and V, a state, a mark), until Reset on K or a new start.
/// Only the host of a game has it: the others see its sky, as they always did.
/// </summary>
public sealed partial class CityGame
{
    FreeWeather? _changing;
    bool _changingStory;                                 // the mode whose day it has
    readonly (int Seed, int Day)?[] _weatherOf = new (int, int)?[2];        // of Free Mode and of Story Mode, once they were played since the game started
    WeatherNow _chased;                                  // the sky as the chaser left it
    CloudSky _skySet;                                    // the same as the clouds have it, and the haze then: whatever else changes them holds the weather
    Haze _hazeSet;
    bool _questHolds, _skyMoves;
    (int Day, WeatherState State, int Holds) _weatherNoted;

    /// <summary>Null before the first step of a drive.</summary>
    internal FreeWeather? Changing => _changing;

    /// <summary>Pictures, measurements and tests have the sky of clouds.txt, as they have the sharpness and the hints of a new game, unless one asks for a day of the plan.</summary>
    bool _plainSky;

    string WeatherMode => _storyMode ? "story_" : "";

    /// <summary>The seed and the day of the mode that is played. The first time since the game started it is the next day, and that is kept.</summary>
    void TakeWeather()
    {
        ref var of = ref _weatherOf[_storyMode ? 1 : 0];
        of ??= WeatherKept.Start(_settings, WeatherMode, _cloudPlan!.Seed);
        (_changing, _changingStory) = (new(_cloudPlan!.Changing(), of.Value.Seed, of.Value.Day), _storyMode);
        (_chased, _skySet, _hazeSet, _questHolds) = (Of(Sky.Now), Sky.Now, Haze.Now, false);
        _plainSky = _settings == null && !Web;
        if (_plainSky) _changing.Hold(_chased);
    }

    /// <summary>Every step of the car, before the clouds move.</summary>
    void StepWeather()
    {
        if (!OwnSky) { _changing = null; return; }
        if (_changing == null || _changingStory != _storyMode)
        {
            if (_pause.Open && (_settings != null || Web)) return;                       // the title screen asks for the mode, and the day of one that isn't played doesn't go on
            TakeWeather();
        }
        var free = _changing!;
        double hour = _day.Hour;
        int day = free.Day;
        free.See(hour);
        if (free.Day != day) KeepDay();
        bool quest = _story.Playing != null;
        if (Sky.Now != _skySet || Haze.Now != _hazeSet)
        {
            (_chased, _skySet, _hazeSet) = (Of(Sky.Now), Sky.Now, Haze.Now);
            if (quest && _questHolds) free.Story(_chased); else free.Hold(_chased);
        }
        if (quest != _questHolds)
        {
            _questHolds = quest;
            if (quest) free.Story(_chased); else free.StoryEnds();
        }
        var next = WeatherChaser.Step(_chased, free.Wanted(hour), (float)CarPhysics.Car.Step);
        _skyMoves = next != _chased;
        if (_skyMoves) SkyIs(next);
        int holds = free.InStory ? 2 : free.Held ? 1 : 0;
        var state = holds == 0 ? free.Plan.StateAt(free.Seed, free.Day, hour) : default;
        if (_weatherNoted != (free.Day, state, holds)) NoteWeather(state, holds);
    }

    void NoteWeather(WeatherState state, int holds)
    {
        var free = _changing!;
        _weatherNoted = (free.Day, state, holds);
        Session?.Note($"weather day={free.Day} kind={free.Plan.Day(free.Seed, free.Day).Kind.ToString().ToLowerInvariant()} state={(holds == 2 ? "story" : holds == 1 ? "held" : state.ToString().ToLowerInvariant())} seed={free.Seed}");
    }

    void KeepDay()
    {
        _weatherOf[_changingStory ? 1 : 0] = (_changing!.Seed, _changing.Day);
        WeatherKept.Day(_settings, _changingStory ? "story_" : "", _changing.Day);
    }

    /// <summary>The sky is this, by the weather itself.</summary>
    void SkyIs(in WeatherNow now)
    {
        _chased = now;
        var way = Flat.Normalize(_cloudPlan!.Sky.Wind);
        var (sin, cos) = MathF.SinCos(now.Turn * MathF.PI / 180);
        Sky.Set((Sky.Now with { Much = now.Much, Rain = now.Rain, Hail = now.Hail }).Toward(new(way.X * cos - way.Y * sin, way.X * sin + way.Y * cos)).Blowing(now.Wind));
        (_skySet, _hazeSet) = (Sky.Now, Haze.Now);
    }

    /// <summary>The sky as a weather. Its lightning is what lightning.txt says.</summary>
    WeatherNow Of(CloudSky sky)
    {
        var way = Flat.Normalize(_cloudPlan!.Sky.Wind);
        return new(sky.Much, sky.Wind.Length(), sky.Rain, -1, sky.Hail, MathF.Atan2(way.X * sky.Wind.Y - way.Y * sky.Wind.X, Flat.Dot(way, sky.Wind)) * 180 / MathF.PI);
    }

    /// <summary>A line "weather" of clouds.txt as a weather.</summary>
    WeatherNow Of(string name) => _cloudPlan!.Weathers[name] is var (much, rain, wind, flashes) ? new(much, wind, rain, flashes ?? -1) : default;

    /// <summary>The share of lightning.txt's flashes that the weather has now, or less than 0 for as many as that file says.</summary>
    float Flashes => _changing is { Held: false, InStory: false } && OwnSky ? _chased.Lightning : -1;

    /// <summary>Nobody sees the picture now, so the sky may jump.</summary>
    bool Unseen => _dark >= 1 || Cover > 0;

    /// <summary>The sky is at once what is wanted now: after a sleep, and where a picture begins.</summary>
    void SkyAtOnce()
    {
        if (_changing == null || !OwnSky) return;
        var wanted = _changing.Wanted(_day.Hour);
        if (wanted == _chased) return;
        SkyIs(wanted);
        Blow();
        BeginRain();
    }

    /// <summary>T: the clock jumps to the next time of daylight.txt, which is the next day when it is an earlier hour.</summary>
    void NextTime()
    {
        double was = _day.Hour;
        _day.Next();
        if (_changing == null) return;
        _changing.Slept(_day.Hour, _day.Hour < was);
        if (_day.Hour < was) KeepDay();
    }

    /// <summary>The plan has the sky, on this day of it, and at once. For a state of states.txt and for tests.</summary>
    internal void PlanWeather(int day)
    {
        (_changing, _changingStory, _questHolds, _plainSky) = (new(_cloudPlan!.Changing(), _cloudPlan.Seed, day), _storyMode, false, false);
        _chased = default;
        SkyAtOnce();
    }

    /// <summary>Reset on K: the plan has the sky again and takes it back little by little, and the clouds have their height. Where no plan has it, it is what clouds.txt says.</summary>
    internal void FreeWeather()
    {
        if (_changing == null || _plainSky) { Sky.Set(_cloudPlan!.Sky); return; }
        Sky.Set(Sky.Now with { Foot = _cloudPlan!.Sky.Foot });
        (_skySet, _chased) = (Sky.Now, Of(Sky.Now));
        _changing.Release();
    }
}
