using Godot;

namespace PotionSoak;

internal static class SoakRestArt
{
    // The rest-site action keeps the game's native ALCHEMIZE art. The relic still
    // uses the bundled cauldron independently in CauldronArt.
    public const string PortraitPath = "res://images/atlases/card_atlas.sprites/colorless/alchemize.tres";
    private static Texture2D? _icon;
    public static Texture2D Icon => _icon ??= ResourceLoader.Load<Texture2D>(PortraitPath) ?? CauldronArt.Icon
        ?? throw new InvalidOperationException("Neither the native Alchemize icon nor the bundled cauldron art could be loaded.");

    public static void Configure(Godot.TextureRect icon, Control outline, ShaderMaterial hsv, bool enabled)
    {
        // Fill the existing button with the original art, without stretching
        // the image or adding a background behind a smaller square crop.
        icon.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered;
        outline.Visible = false;
        hsv.SetShaderParameter("h", 1f);
        hsv.SetShaderParameter("s", enabled ? 1f : 0f);
        hsv.SetShaderParameter("v", enabled ? 1f : 0.6f);
    }
}
