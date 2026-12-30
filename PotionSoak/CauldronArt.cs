using Godot;

namespace PotionSoak;

/// <summary>
/// Loads the bundled custom cauldron illustration as a Godot
/// texture. A mod DLL cannot reference a new res:// atlas sprite at runtime, so the
/// relic icon getters are redirected to this cache.
/// </summary>
internal static class CauldronArt
{
    private const string ResourceName = "PotionSoak.Assets.potion_cauldron.png";
    private static bool _loaded;
    private static Texture2D? _icon;
    private static Texture2D? _outline;

    internal static Texture2D? Icon
    {
        get
        {
            EnsureLoaded();
            return _icon;
        }
    }

    internal static Texture2D? Outline
    {
        get
        {
            EnsureLoaded();
            return _outline;
        }
    }

    private static void EnsureLoaded()
    {
        if (_loaded) return;
        _loaded = true;
        using Stream? stream = typeof(CauldronArt).Assembly.GetManifestResourceStream(ResourceName);
        if (stream is null) return;
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var source = new Image();
        if (source.LoadPngFromBuffer(buffer.ToArray()) != Error.Ok) return;

        int width = source.GetWidth();
        int height = source.GetHeight();
        var silhouette = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        // The source art is 256px for the large inspection view; four source
        // pixels keep roughly the same outline weight as two did at 128px.
        const int radius = 4;
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            if (source.GetPixel(x, y).A > 0.08f) continue;
            bool edge = false;
            for (int dy = -radius; dy <= radius && !edge; dy++)
            for (int dx = -radius; dx <= radius; dx++)
            {
                int nx = x + dx, ny = y + dy;
                if (nx < 0 || ny < 0 || nx >= width || ny >= height) continue;
                if (source.GetPixel(nx, ny).A <= 0.12f) continue;
                edge = true;
                break;
            }
            if (edge) silhouette.SetPixel(x, y, Colors.White);
        }

        _icon = ImageTexture.CreateFromImage(source);
        _outline = ImageTexture.CreateFromImage(silhouette);
    }
}
