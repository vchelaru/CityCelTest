using System.Runtime.InteropServices;

namespace CityCelTest;

/// <summary>
/// Writes an .mp4 with the encoder that is part of macOS (AVFoundation), and copies the drawn frame into memory that the graphics card and the encoder share,
/// so that no pixels pass through the game. GL calls belong on the game's thread, and those of the file on one other.
/// </summary>
static class MacVideo
{
    const string ObjC = "/usr/lib/libobjc.dylib", CoreVideo = "/System/Library/Frameworks/CoreVideo.framework/CoreVideo", CoreFoundation = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation",
        Gl = "/System/Library/Frameworks/OpenGL.framework/OpenGL", Surfaces = "/System/Library/Frameworks/IOSurface.framework/IOSurface", Foundation = "/System/Library/Frameworks/AVFoundation.framework/AVFoundation";

    [DllImport(ObjC)] static extern nint objc_getClass(string name);
    [DllImport(ObjC)] static extern nint sel_registerName(string name);
    [DllImport(ObjC)] static extern nint objc_autoreleasePoolPush();
    [DllImport(ObjC)] static extern void objc_autoreleasePoolPop(nint pool);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern nint Send(nint to, nint what);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern nint Send(nint to, nint what, nint a);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern nint Send(nint to, nint what, nint a, nint b);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern nint Send(nint to, nint what, nint a, nint b, out nint c);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern nint Send(nint to, nint what, [MarshalAs(UnmanagedType.LPUTF8Str)] string a);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern nint Send(nint to, nint what, Time a);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern byte Append(nint to, nint what, nint buffer, Time at);
    [DllImport(CoreFoundation)] static extern void CFRelease(nint thing);
    [DllImport(CoreVideo)] static extern int CVPixelBufferPoolCreate(nint allocator, nint pool, nint buffer, out nint made);
    [DllImport(CoreVideo)] static extern int CVPixelBufferPoolCreatePixelBuffer(nint allocator, nint pool, out nint buffer);
    [DllImport(CoreVideo)] static extern nint CVPixelBufferGetIOSurface(nint buffer);
    [DllImport(Surfaces)] static extern uint IOSurfaceGetID(nint surface);
    [DllImport(Gl)] static extern nint CGLGetCurrentContext();
    [DllImport(Gl)] static extern int CGLTexImageIOSurface2D(nint context, int target, int inside, int width, int height, int format, int type, nint surface, int plane);
    [DllImport(Gl)] static extern void glGetIntegerv(int what, out int value);
    [DllImport(Gl)] static extern byte glIsEnabled(int what);
    [DllImport(Gl)] static extern void glEnable(int what);
    [DllImport(Gl)] static extern void glDisable(int what);
    [DllImport(Gl)] static extern void glGenTextures(int n, out uint texture);
    [DllImport(Gl)] static extern void glDeleteTextures(int n, in uint texture);
    [DllImport(Gl)] static extern void glBindTexture(int target, uint texture);
    [DllImport(Gl)] static extern void glGenFramebuffers(int n, out uint buffer);
    [DllImport(Gl)] static extern void glDeleteFramebuffers(int n, in uint buffer);
    [DllImport(Gl)] static extern void glBindFramebuffer(int target, uint buffer);
    [DllImport(Gl)] static extern void glFramebufferTexture2D(int target, int part, int kind, uint texture, int level);
    [DllImport(Gl)] static extern int glCheckFramebufferStatus(int target);
    [DllImport(Gl)] static extern void glBlitFramebuffer(int x0, int y0, int x1, int y1, int toX0, int toY0, int toX1, int toY1, int what, int filter);
    [DllImport(Gl)] static extern nint glFenceSync(int condition, int flags);
    [DllImport(Gl)] static extern int glClientWaitSync(nint fence, int flags, ulong nanoseconds);
    [DllImport(Gl)] static extern void glDeleteSync(nint fence);
    [DllImport(Gl)] static extern void glFlush();

    /// <summary>CMTime.</summary>
    [StructLayout(LayoutKind.Sequential)]
    readonly struct Time(long value, int scale)
    {
        readonly long _value = value;
        readonly int _scale = scale;
        readonly uint _valid = 1;
        readonly long _epoch = 0;
    }

    static nint Class(string name) => objc_getClass(name) is var c and not 0 ? c : throw new InvalidOperationException($"this Mac has no {name}");
    static nint Call(nint to, string what) => Send(to, sel_registerName(what));
    static nint Call(nint to, string what, nint a) => Send(to, sel_registerName(what), a);
    static nint Call(nint to, string what, nint a, nint b) => Send(to, sel_registerName(what), a, b);
    static nint Text(string s) => Send(Class("NSString"), sel_registerName("stringWithUTF8String:"), s);
    static nint Number(long n) => Call(Class("NSNumber"), "numberWithLongLong:", (nint)n);
    static string Read(nint text) => text == 0 ? "" : Marshal.PtrToStringUTF8(Call(text, "UTF8String")) ?? "";
    static nint Constant(string library, string name) => Marshal.ReadIntPtr(NativeLibrary.GetExport(NativeLibrary.Load(library), name));
    static nint Video(string name) => Constant(Foundation, "AVVideo" + name);

    static nint Table(params (nint Key, nint Value)[] entries)
    {
        nint table = Call(Class("NSMutableDictionary"), "dictionary");
        foreach (var (key, value) in entries) Call(table, "setObject:forKey:", value, key);
        return table;
    }

    /// <summary>The frames on the graphics card.</summary>
    public sealed class Frames : IDisposable
    {
        const int Rectangle = 0x84F5, Draw = 0x8CA9, Read = 0x8CA8, Scissor = 0x0C11;
        readonly int _width, _height;
        readonly nint _pool;
        readonly Dictionary<uint, (uint Texture, uint Buffer)> _targets = new();          // by surface: the pool gives the same few again and again
        readonly Queue<(nint Fence, nint Buffer, long Number)> _drawing = new();

        public Frames(int width, int height)
        {
            (_width, _height) = (width, height);
            nint memory = objc_autoreleasePoolPush();
            int error = CVPixelBufferPoolCreate(0, 0, Table((Constant(CoreVideo, "kCVPixelBufferPixelFormatTypeKey"), Number(0x42475241)),          // BGRA
                (Constant(CoreVideo, "kCVPixelBufferWidthKey"), Number(width)), (Constant(CoreVideo, "kCVPixelBufferHeightKey"), Number(height)),
                (Constant(CoreVideo, "kCVPixelBufferIOSurfacePropertiesKey"), Table())), out _pool);
            objc_autoreleasePoolPop(memory);
            if (error != 0) throw new InvalidOperationException($"no memory for the frames ({error})");
        }

        /// <summary>Copies what the window shows so far. from: the size of the window.</summary>
        public void Copy(int fromWidth, int fromHeight, (int X, int Y, int Width, int Height) to, long number)
        {
            if (CVPixelBufferPoolCreatePixelBuffer(0, _pool, out nint buffer) is not 0 and var error) throw new InvalidOperationException($"no memory for the frames ({error})");
            glGetIntegerv(Draw - 3, out int draw);                       // GL_DRAW_FRAMEBUFFER_BINDING
            glGetIntegerv(0x8CAA, out int read);
            bool scissor = glIsEnabled(Scissor) != 0;
            if (scissor) glDisable(Scissor);
            nint surface = CVPixelBufferGetIOSurface(buffer);
            uint id = IOSurfaceGetID(surface);
            if (_targets.TryGetValue(id, out var target)) glBindFramebuffer(Draw, target.Buffer);
            else
            {
                glGetIntegerv(0x84F6, out int bound);                    // GL_TEXTURE_BINDING_RECTANGLE
                glGenTextures(1, out target.Texture);
                glBindTexture(Rectangle, target.Texture);
                error = CGLTexImageIOSurface2D(CGLGetCurrentContext(), Rectangle, 0x8058, _width, _height, 0x80E1, 0x8367, surface, 0);
                glBindTexture(Rectangle, (uint)bound);
                glGenFramebuffers(1, out target.Buffer);
                glBindFramebuffer(Draw, target.Buffer);
                glFramebufferTexture2D(Draw, 0x8CE0, Rectangle, target.Texture, 0);
                _targets[id] = target;
                if (error != 0 || glCheckFramebufferStatus(Draw) != 0x8CD5) throw new InvalidOperationException($"the graphics card can't draw into a video ({error})");
            }
            glBindFramebuffer(Read, 0);
            // GL counts from the bottom, and the video from the top
            glBlitFramebuffer(0, 0, fromWidth, fromHeight, to.X, to.Y + to.Height, to.X + to.Width, to.Y, 0x4000, fromWidth == to.Width && fromHeight == to.Height ? 0x2600 : 0x2601);
            _drawing.Enqueue((glFenceSync(0x9117, 0), buffer, number));
            glFlush();
            glBindFramebuffer(Draw, (uint)draw);
            glBindFramebuffer(Read, (uint)read);
            if (scissor) glEnable(Scissor);
        }

        /// <summary>The oldest frame, once the graphics card is done with it. wait: until then.</summary>
        public bool Ready(bool wait, out nint buffer, out long number)
        {
            (buffer, number) = (0, 0);
            if (!_drawing.TryPeek(out var first) || glClientWaitSync(first.Fence, wait ? 1 : 0, wait ? 1_000_000_000ul : 0) == 0x911B) return false;
            glDeleteSync(first.Fence);
            (_, buffer, number) = _drawing.Dequeue();
            return true;
        }

        public void Dispose()
        {
            foreach (var (fence, buffer, _) in _drawing) { glDeleteSync(fence); Free(buffer); }
            _drawing.Clear();
            foreach (var (texture, buffer) in _targets.Values) { glDeleteFramebuffers(1, buffer); glDeleteTextures(1, texture); }
            CFRelease(_pool);
        }
    }

    public static void Free(nint buffer) => CFRelease(buffer);

    /// <summary>The file.</summary>
    public sealed class File : IDisposable
    {
        readonly nint _writer, _input, _adaptor;

        public File(string path, int width, int height)
        {
            nint memory = objc_autoreleasePoolPush();
            try
            {
                NativeLibrary.Load(Foundation);
                nint kind = Constant(Foundation, "AVMediaTypeVideo"), rec709 = Video("YCbCrMatrix_ITU_R_709_2");
                nint settings = Table((Video("CodecKey"), Video("CodecTypeH264")), (Video("WidthKey"), Number(width)), (Video("HeightKey"), Number(height)),
                    (Video("ColorPropertiesKey"), Table((Video("ColorPrimariesKey"), Video("ColorPrimaries_ITU_R_709_2")), (Video("TransferFunctionKey"), Video("TransferFunction_ITU_R_709_2")), (Video("YCbCrMatrixKey"), rec709))),
                    (Video("CompressionPropertiesKey"), Table((Video("AverageBitRateKey"), Number((long)(width * height * VideoClock.Rate * BitsPerPixel))),
                        (Video("ExpectedSourceFrameRateKey"), Number(VideoClock.Rate)), (Video("ProfileLevelKey"), Video("ProfileLevelH264HighAutoLevel")))));
                nint url = Call(Class("NSURL"), "fileURLWithPath:", Text(path)), type = Constant(Foundation, "AVFileTypeMPEG4");
                _writer = Send(Call(Class("AVAssetWriter"), "alloc"), sel_registerName("initWithURL:fileType:error:"), url, type, out nint error);
                if (_writer == 0) throw new IOException(Explain(error));
                if ((byte)Call(_writer, "canApplyOutputSettings:forMediaType:", settings, kind) == 0) throw new InvalidOperationException($"macOS makes no video of {width} x {height}");
                _input = Call(Call(Class("AVAssetWriterInput"), "alloc"), "initWithMediaType:outputSettings:", kind, settings);
                Call(_input, "setExpectsMediaDataInRealTime:", 1);
                _adaptor = Call(Call(Class("AVAssetWriterInputPixelBufferAdaptor"), "alloc"), "initWithAssetWriterInput:sourcePixelBufferAttributes:", _input, 0);
                Call(_writer, "addInput:", _input);
                // so that what was written can still be played if the game or the disk gives up
                Send(_writer, sel_registerName("setMovieFragmentInterval:"), new Time(5, 1));
                if ((byte)Call(_writer, "startWriting") == 0) throw Failure();
                Send(_writer, sel_registerName("startSessionAtSourceTime:"), new Time(0, VideoClock.Rate));
            }
            catch { Dispose(); throw; }
            finally { objc_autoreleasePoolPop(memory); }
        }

        const double BitsPerPixel = .2;

        IOException Failure() => new(Explain(Call(_writer, "error")));

        static string Explain(nint error)
        {
            if (error == 0) return "macOS gave no reason";
            for (nint e = error; e != 0; e = Call(Call(e, "userInfo"), "objectForKey:", Text("NSUnderlyingError")))
                if ((Read(Call(e, "domain")), (long)Call(e, "code")) is ("AVFoundationErrorDomain", -11807) or ("NSPOSIXErrorDomain", 28) or ("NSOSStatusErrorDomain", -34) or ("NSCocoaErrorDomain", 640)) return "the disk is full";
            return $"{Read(Call(error, "localizedDescription"))} ({Call(error, "code")})";
        }

        public void Add(nint buffer, long number)
        {
            nint memory = objc_autoreleasePoolPush();
            try
            {
                while ((byte)Call(_input, "isReadyForMoreMediaData") == 0)
                {
                    if (Call(_writer, "status") != 1) throw Failure();
                    Thread.Sleep(1);
                }
                if (Append(_adaptor, sel_registerName("appendPixelBuffer:withPresentationTime:"), buffer, new Time(number, VideoClock.Rate)) == 0) throw Failure();
            }
            finally { objc_autoreleasePoolPop(memory); }
        }

        /// <summary>length: in frames.</summary>
        public void Finish(long length)
        {
            nint memory = objc_autoreleasePoolPush();
            try
            {
                Call(_input, "markAsFinished");
                Send(_writer, sel_registerName("endSessionAtSourceTime:"), new Time(length, VideoClock.Rate));
                if ((byte)Call(_writer, "finishWriting") == 0) throw Failure();
            }
            finally { objc_autoreleasePoolPop(memory); }
        }

        public void Dispose()
        {
            foreach (nint thing in new[] { _adaptor, _input, _writer })
                if (thing != 0) Call(thing, "release");
        }
    }
}
