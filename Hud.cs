using Gum;
using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using RenderingLibrary;
using RenderingLibrary.Graphics;

namespace CityCelTest;

/// <summary>
/// What Gum draws into the picture of the world, before that is brought to the size of the window. The dials, the key hints, the frame of the mirror and the quest of now stand on layers of their
/// own and take no mouse. The windows with text to read (Windows) come after them, into the same picture, so that one sharpness is that of everything.
/// </summary>
static class Hud
{
    static readonly List<(Layer Layer, GraphicalUiElement Root)> Roots = new();
    static readonly List<Layer> Now = new() { null! };
    /// <summary>For tests: every root that was added.</summary>
    internal static IEnumerable<GraphicalUiElement> Added => Roots.Select(r => r.Root);
    static (float, float) _canvas;

    /// <summary>Of the picture that is drawn into now, in pixels.</summary>
    static float Zoom(Point picture) => picture.Y / 720f;

    /// <summary>root: with its children, on this layer from now on.</summary>
    public static void Add(GraphicalUiElement root, Layer layer)
    {
        root.AddToManagers(SystemManagers.Default, layer);
        Roots.Add((layer, root));
    }

    /// <summary>Into what is drawn into now, which is a picture of this size. Its layout is the same at any size.</summary>
    public static void Draw(Layer layer, Point picture) => At(picture, layer, static (renderer, layer) =>
    {
        Now[0] = layer;
        renderer.Draw(SystemManagers.Default, Now);
        renderer.ForceEnd();                                                    // else what Gum has collected would go into whatever is drawn into next
    });

    /// <summary>The picture that the windows of Gum are drawn into in this frame, which is brought to the size of the window after them. Null: they are drawn into the window itself.</summary>
    public static Point? Into;

    /// <summary>What Gum shows in its own root, or only this layer: into the picture of this frame, at its size. The mouse still counts in the window, because Gum reads it at the window's zoom.</summary>
    public static void Windows(Layer? layer = null)
    {
        if (Into is not { } picture)
        {
            if (layer == null) GumService.Default.Draw(); else SystemManagers.Default.Draw(layer);
            return;
        }
        var renderer = SystemManagers.Default.Renderer;
        float window = renderer.Camera.Zoom;
        renderer.Camera.Zoom = Zoom(picture);
        try
        {
            if (layer == null) GumService.Default.Draw(); else SystemManagers.Default.Draw(layer);
            renderer.ForceEnd();
        }
        finally { renderer.Camera.Zoom = window; }
    }

    /// <summary>Lets Gum read the mouse and the keys, for all of its own root or only for this window. Gum takes the size of the window from what is drawn into at that moment, and looks for
    /// the mouse with it; in the middle of a frame that is the picture. So it is told the window's for as long as this takes.</summary>
    public static void Update(GameTime time, GraphicalUiElement? only = null)
    {
        var device = SystemManagers.Default.Renderer.GraphicsDevice;
        var picture = device.Viewport;
        device.Viewport = new(0, 0, device.PresentationParameters.BackBufferWidth, device.PresentationParameters.BackBufferHeight);
        try
        {
            if (only == null) GumService.Default.Update(time); else GumService.Default.Update(time, only);
        }
        finally { device.Viewport = picture; }
    }

    /// <summary>Only makes the letters for this size, which Gum does a quarter of a second after it changed.</summary>
    public static void Prepare(Layer layer, Point picture) => At(picture, layer, static (renderer, layer) => renderer.PreRenderRoots(layer.Renderables));

    /// <summary>A layer can have a zoom of its own, but Gum makes the letters of a text inside a container for that of the camera. So it is the camera's for as long as this takes.</summary>
    static void At(Point picture, Layer layer, Action<Renderer, Layer> draw)
    {
        // Gum follows the size of the window only with what is in its own root
        var canvas = (GraphicalUiElement.CanvasWidth, GraphicalUiElement.CanvasHeight);
        if (canvas != _canvas)
        {
            _canvas = canvas;
            foreach (var (_, root) in Roots) root.UpdateLayout();
        }
        var renderer = SystemManagers.Default.Renderer;
        float window = renderer.Camera.Zoom;
        renderer.Camera.Zoom = Zoom(picture);
        try { draw(renderer, layer); }
        finally { renderer.Camera.Zoom = window; }
    }
}
