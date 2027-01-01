using Gum;
using Gum.GueDeriving;
using Gum.Wireframe;
using Microsoft.Xna.Framework;
using RenderingLibrary;
using RenderingLibrary.Graphics;

namespace CityCelTest;

/// <summary>
/// What Gum draws into the picture of the world, before that is brought to the size of the window: the dials, the key hints, the frame of the mirror, the quest of now. They stand on layers of their
/// own, so that Gum doesn't draw them with the windows that have text to read, which come after that, at the size of the window. None of it takes the mouse.
/// </summary>
static class Hud
{
    static readonly List<(Layer Layer, GraphicalUiElement Root)> Roots = new();
    static readonly List<Layer> Now = new() { null! };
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
