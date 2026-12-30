namespace PotionSoak;

/// <summary>
/// Pure geometry for the custom soak bar. STS2 uses canvas_items stretch with
/// aspect=expand on a 1920x1080 base, so logical height grows on 16:10 (e.g. Steam Deck)
/// and logical width grows on ultrawide. Keeping these rules outside Godot nodes makes
/// 720p, 16:10 and ultrawide checks verifiable in unit tests.
/// </summary>
public readonly record struct SoakViewportSize(float Width, float Height);

public readonly record struct SoakBarMetrics(
    float BarWidth,
    float BarHeight,
    float BarToCards,
    float BottomInset,
    float ScrollWidth,
    float ScrollHeight,
    float InfoMinWidth,
    float FinishWidth,
    float MarginX,
    float RowGap);

public static class SoakBarLayout
{
    public const float BaseWidth = 1920f;
    public const float BaseHeight = 1080f;
    public const float HudGap = 10f;
    // Native BottomLabel strip occupies [H-57, H-17]; keep cards above it.
    public const float NativeBottomTextTop = 57f;
    // Native Confirm/Close buttons occupy [H-354, H-244] on left/right edges.
    public const float NativeSideButtonsTop = 354f;

    public static SoakViewportSize LogicalForWindow(int pixelWidth, int pixelHeight)
    {
        if (pixelWidth <= 0 || pixelHeight <= 0) return new SoakViewportSize(BaseWidth, BaseHeight);
        float scale = Math.Min(pixelWidth / BaseWidth, pixelHeight / BaseHeight);
        return new SoakViewportSize(pixelWidth / scale, pixelHeight / scale);
    }

    public static SoakBarMetrics Compute(float viewportWidth, float viewportHeight, int potionCount)
    {
        float vw = viewportWidth > 0f ? viewportWidth : BaseWidth;
        float width = Math.Clamp(vw * 0.64f, 1080f, 1360f);
        width = Math.Min(width, Math.Max(480f, vw - 32f));
        const float marginX = 22f;
        const float rowGap = 20f;
        const float finishWidth = 212f;
        const float infoMinWidth = 340f;
        float maxBeltWidth = Math.Max(132f, width - 2f * marginX - 2f * rowGap - finishWidth - infoMinWidth);
        float naturalBelt = Math.Max(62f, Math.Max(1, potionCount) * 70f - 8f);
        float scrollWidth = Math.Min(naturalBelt, maxBeltWidth);
        return new SoakBarMetrics(
            BarWidth: width,
            BarHeight: 124f,
            BarToCards: 14f,
            BottomInset: 76f,
            ScrollWidth: scrollWidth,
            ScrollHeight: 68f,
            InfoMinWidth: infoMinWidth,
            FinishWidth: finishWidth,
            MarginX: marginX,
            RowGap: rowGap);
    }

    public static float BarTop(float hudBottom) => hudBottom + HudGap;
    public static float CardViewportTop(float barTop, SoakBarMetrics m) => barTop + m.BarHeight + m.BarToCards;
    public static float CardViewportBottom(float viewportHeight, SoakBarMetrics m) => viewportHeight - m.BottomInset;
}