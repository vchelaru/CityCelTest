using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CityCelTest;

/// <summary>Records what the player sees as an .mp4 in out/videos/, from one press of V to the next. Nothing in there is ever deleted.</summary>
public sealed class Video(bool show = true) : IDisposable
{
    const int Most = 12;                              // frames that wait for the encoder; those after them are left out, and the one before stays longer
    const double Shown = 8;

    public static string Folder { get; set; } = "";

    /// <summary>One recording. The game's thread copies frames, and another one encodes them and writes the file.</summary>
    sealed class Take
    {
        public readonly string Path;
        public readonly int Width, Height;
        public readonly VideoClock Clock = new();
        public readonly MacVideo.Frames Frames;
        public readonly BlockingCollection<(nint Buffer, long Number)> Done = new();
        public double? Began;
        public int Waiting, Repeated;
        public volatile string? Problem;
        readonly Thread _writer;

        public Take(int width, int height)
        {
            string folder = Folder != "" ? Folder : System.IO.Path.Combine(CityFiles.Root, "out", "videos");
            Directory.CreateDirectory(folder);
            Path = System.IO.Path.Combine(folder, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture) + ".mp4");
            (Width, Height) = (width / 2 * 2, height / 2 * 2);              // H.264 has no odd sizes
            Frames = new(Width, Height);
            _writer = new Thread(Write) { IsBackground = true, Name = "video" };
            _writer.Start();
        }

        public bool Finished => !_writer.IsAlive;
        public void Join() => _writer.Join();

        void Write()
        {
            nint last = 0;
            long next = 0;
            try
            {
                using var file = new MacVideo.File(Path, Width, Height);
                foreach (var (buffer, number) in Done.GetConsumingEnumerable())
                {
                    for (; last != 0 && next < number; next++, Repeated++) file.Add(last, next);
                    if (last != 0) MacVideo.Free(last);
                    last = buffer;
                    file.Add(buffer, number);
                    next = number + 1;
                    Interlocked.Decrement(ref Waiting);
                }
                file.Finish(next);
            }
            catch (Exception e) when (e is IOException or InvalidOperationException or DllNotFoundException or EntryPointNotFoundException) { Problem = e.Message; }
            if (last != 0) MacVideo.Free(last);
        }
    }

    Take? _take;
    bool _ending;
    double _now, _until;
    string _text = "";
    int _second = -1;
    Texture2D? _disc;

    public bool On => _take != null && !_ending;
    /// <summary>The file of the last recording, and how many of its frames stand in for one that didn't come in time.</summary>
    public (string Path, int Repeated) Last { get; private set; }

    /// <summary>Begins, or ends and saves.</summary>
    public void Toggle(GraphicsDevice device)
    {
        if (_take != null) { if (!_ending) End(); return; }
        if (!OperatingSystem.IsMacOS()) { Say("Videos can only be recorded on a Mac"); return; }
        try
        {
            _take = new Take(device.PresentationParameters.BackBufferWidth, device.PresentationParameters.BackBufferHeight);
            (_second, _until) = (-1, 0);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException or DllNotFoundException or EntryPointNotFoundException) { Say("No video: " + e.Message); }
    }

    /// <summary>What is drawn at this moment belongs in the video, and what comes after it in the frame doesn't.</summary>
    public void Frame(GraphicsDevice device, GameTime time)
    {
        _now = time.TotalGameTime.TotalSeconds;
        if (_take is not { } take) return;
        if (_ending)
        {
            if (take.Finished) Close();
            return;
        }
        if (take.Problem != null) { End(); return; }
        _take.Began ??= _now;
        try
        {
            Pass(false);
            if (take.Clock.Take(_now) is not { } number || Volatile.Read(ref take.Waiting) >= Most) return;
            int width = device.PresentationParameters.BackBufferWidth, height = device.PresentationParameters.BackBufferHeight;
            take.Frames.Copy(width, height, VideoClock.Fit(width, height, take.Width, take.Height), number);
            Interlocked.Increment(ref take.Waiting);
        }
        catch (InvalidOperationException e)
        {
            take.Problem = e.Message;
            End();
        }
    }

    /// <summary>Hands the frames that the graphics card has finished to the encoder.</summary>
    void Pass(bool wait)
    {
        while (_take!.Frames.Ready(wait, out nint buffer, out long number)) _take.Done.Add((buffer, number));
    }

    void End()
    {
        Pass(true);
        _take!.Done.CompleteAdding();
        _take.Frames.Dispose();
        _ending = true;
    }

    void Close()
    {
        var take = _take!;
        (_take, _ending) = (null, false);
        while (take.Done.TryTake(out var left)) MacVideo.Free(left.Buffer);          // after a problem
        take.Done.Dispose();
        Last = (take.Path, take.Repeated);
        Say(take.Problem is { } problem ? $"The video stopped: {problem}" : $"Video saved: {Path.GetFileName(take.Path)}");
        if (show && take.Problem == null) Process.Start("open", ["-R", take.Path])?.Dispose();
    }

    void Say(string text) => (_text, _until) = (text, _now + Shown);

    /// <summary>The red dot and the time, or what became of the video, left of the clock. Not in the video.</summary>
    public void Draw(SpriteBatch sprites, SpriteFont font, Texture2D dot, Func<string, float, string> wrapped)
    {
        if (_take == null && _now >= _until) return;
        var window = sprites.GraphicsDevice.Viewport;
        float unit = window.Height / 720f, right = window.Width - 142 * unit;
        if (On)
        {
            int second = (int)(_now - (_take!.Began ?? _now));
            if (second != _second) _text = $"{(_second = second) / 60}:{second % 60:00}";
        }
        string text = _ending ? "Saving the video" : On ? _text : wrapped(_text, right - 200 * unit);
        var size = font.MeasureString(text) * 1.3f;
        float room = On ? 24 : 0;
        var at = new Vector2((int)(right - size.X), (int)(20 * unit));
        sprites.Begin();
        sprites.Draw(dot, new Rectangle((int)(at.X - room) - 8, (int)at.Y - 4, (int)(size.X + room) + 16, (int)size.Y + 8), Color.Black);
        if (On) sprites.Draw(_disc ??= Disc(sprites.GraphicsDevice), new Rectangle((int)(at.X - room), (int)(at.Y + size.Y / 2) - 8, 16, 16), Color.Red);
        sprites.DrawString(font, text, at, Color.White, 0, Vector2.Zero, 1.3f, SpriteEffects.None, 0);
        sprites.End();
    }

    static Texture2D Disc(GraphicsDevice device)
    {
        const int size = 32;
        var disc = new Texture2D(device, size, size);
        disc.SetData(Enumerable.Range(0, size * size).Select(i => Color.White * Math.Clamp(size / 2f - Vector2.Distance(new(i % size + .5f, i / size + .5f), new(size / 2f)), 0, 1)).ToArray());
        return disc;
    }

    /// <summary>Quitting saves the video too.</summary>
    public void Dispose()
    {
        if (On) End();
        if (_take != null)
        {
            _take.Join();
            Close();
        }
        _disc?.Dispose();
    }
}
