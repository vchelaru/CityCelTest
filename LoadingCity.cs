using System.Diagnostics;
using CityGen;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;

namespace CityCelTest;

/// <summary>
/// Loading in steps, with a ring on screen that fills up. Each step gives how much of the whole it was: about the milliseconds that it takes. Null: it waits for
/// another thread, so a frame can be drawn. A new part is made on another thread with Beside.Do, begun beside the city, or in steps of a few milliseconds here;
/// its numbers count toward All.
/// </summary>
public sealed partial class CityGame
{
    /// <summary>What all steps give together. A test compares it.</summary>
    internal const float All = 1250;
    /// <summary>All steps of the last load together.</summary>
    internal static float Counted { get; private set; }

    Task<((string Name, string Text)[] Texts, IWorldSource Source, Task<BuiltRegion> Built)>? _begun;          // before there is a window
    Loading? _loading;
    StartWatch? _startWatch;                                         // only in a played game, which has a recording
    /// <summary>Called once, when the city is on screen.</summary>
    public Action? Loaded { get; init; }
    IEnumerator<float?>? _steps;
    IEnumerator<string>? _draws, _nightDraws;                        // see FirstDraws. In a browser only a few: there everybody waits for them

    /// <summary>Milliseconds of loading between two frames. In a browser, where nothing goes on beside it, more.</summary>
    double Turn => _loading == null ? double.MaxValue : Web ? WebTurn(_between - _worked) : 10;

    /// <summary>
    /// A browser loads only inside its frames. Without a graphics card a frame of the ring takes 0.1 s, and with 30 ms of loading in each the page
    /// stood idle for most of a start. waited: the milliseconds of the last frame that were not loading. Three times that is loaded, so at least three quarters of the time.
    /// </summary>
    internal static double WebTurn(double waited) => Math.Clamp(3 * waited, 30, 250);

    long _turnBegan;
    double _between, _worked;                                        // of the last frame: from its loading to this one's, and the loading in it
    int _told = -1;
    /// <summary>Called with the percent of the city that is loaded, when it changes: for check.mjs, which says where a start stood when it gives up.</summary>
    public Action<int>? Loads { get; init; }

    /// <summary>The files of the city, and the region of the start, which stays there for the maps.</summary>
    ((string Name, string Text)[], IWorldSource, Task<BuiltRegion>) BeginCity()
    {
        var texts = CityFiles.CityTexts();
        if (_runs.City != null) Catalog.Use(BuildingType.Load(CityFiles.Buildings));
        var source = (_map?.Built ?? _runs.Built) is { } built ? new CitySource(built) : Source(texts);
        return (texts, source, source.Ask(0));
    }

    /// <summary>Loads all of it before it returns, as the automatic runs and H do.</summary>
    static void Finish(IEnumerable<float?> steps)
    {
        Counted = 0;
        foreach (var step in steps)
            if (step is { } done) Counted += done;
            else if (!Beside.Alone) Thread.Sleep(1);
    }

    /// <summary>What the ring shows. Null: it is gone.</summary>
    internal float? RingShows => _loading?.Shown;

    internal void BeginLoading()
    {
        var palette = ReadPalette();
        StartRenderer(palette);
        _loading = new Loading(GraphicsDevice, _renderer, palette, Web ? Loading.Page : 0);
        _steps = LoadCity().GetEnumerator();
        _draws = FirstDraws.Ahead(GraphicsDevice, _fx, false, Web).GetEnumerator();
        if (!Web) _nightDraws = FirstDraws.Ahead(GraphicsDevice, _fx, true).GetEnumerator();
        Counted = 0;
    }

    /// <summary>For an automatic run about the drive: the first draws that loading does otherwise.</summary>
    internal void DrawAhead()
    {
        foreach (string _ in FirstDraws.Ahead(GraphicsDevice, _fx, false, Web)) { }
    }

    /// <summary>In every frame until the ring is full.</summary>
    void GoOnLoading(GameTime time)
    {
        _keys = Keyboard.GetState();                                          // what is held down now isn't pressed later
        _letGoZ = false;
        if (IsActive && _keys.IsKeyDown(Keys.Escape) && !Web) { Exit(); return; }
        if (!_loading!.Drawn) return;                                         // first of all it is on screen
        bool all = _steps == null;                                            // and drawn once, which takes longer the first time
        long start = Stopwatch.GetTimestamp();
        if (_turnBegan != 0) _between = Stopwatch.GetElapsedTime(_turnBegan, start).TotalMilliseconds;
        _turnBegan = start;
        while (_startWatch?.Idle != true && _steps != null && Stopwatch.GetElapsedTime(start).TotalMilliseconds < Turn)
        {
            long from = SlowFrames.Clock();
            bool more = _steps.MoveNext();
            SlowFrames.Step("city", Counted, from);                           // a frame of a second says which step was its longest
            if (!more)
            {
                if (Draw(_draws)) continue;
                _nightDraws?.Dispose();                                       // the rest waits for the next start, or for the night
                _steps = null;
            }
            else if (_steps.Current is { } done) Counted += done;
            else if (!Draw(_draws) && !Draw(_nightDraws)) break;              // while it waits for another thread, the graphics card has nothing to do
        }

        static bool Draw(IEnumerator<string>? draws)
        {
            long from = SlowFrames.Clock();
            if (draws?.MoveNext() != true) return false;
            SlowFrames.Step(draws.Current, float.NaN, from);
            return true;
        }
        _worked = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        if (Loads != null && (int)(100 * Math.Min(Counted / All, 1)) is var percent && percent != _told) Loads(_told = percent);
        _loading.Made(all ? 1 : Math.Min(Counted / All, .95f));
        _loading.Step((float)time.ElapsedGameTime.TotalSeconds);
        if (!_loading.Over) return;
        _loading.Dispose();
        _loading = null;
        _startWatch?.Phase(null);
        if (TitleFirst) _pause.ShowTitle();
        if (_runs.State is { } state)
            try { Load(GameState.Read(state)); }
            catch (FormatException e) { Problem(e.Message); }
        Loaded?.Invoke();
    }
}
