using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Models;

namespace PotionSoak;

/// <summary>
/// Pure rules for the Cauldron: potion potency, the per-rest-site allowance and the
/// three escalating boss/player thresholds. Kept separate so the arithmetic can be
/// checked without a running combat.
/// </summary>
public static class CauldronRules
{
    public const int BaseCapacity = 4;
    public const int FirstThreshold = 6;
    public const int SecondThreshold = 12;
    public const int ThirdThreshold = 18;
    public const int MaxTier = 3;

    public static int CapacityForAct(int actIndex) => BaseCapacity + Math.Max(0, actIndex);

    public static int Potency(PotionModel potion) => Potency(potion.Rarity);

    public static int Potency(PotionRarity rarity) => rarity switch
    {
        PotionRarity.Rare => 4,
        PotionRarity.Uncommon => 3,
        // Common is 2. Event/Token potions (Glowwater, Foul Potion, Potion-Shaped
        // Rock) have no separate rarity rule in the design, so they use Common.
        _ => 2
    };

    public static int TierFor(int totalPotency)
    {
        if (totalPotency >= ThirdThreshold) return 3;
        if (totalPotency >= SecondThreshold) return 2;
        if (totalPotency >= FirstThreshold) return 1;
        return 0;
    }

    /// <summary>New tier reached by adding one soak, or 0 when the tier is unchanged.</summary>
    public static int NextTierAfter(int totalPotency, int addedPotency)
    {
        int next = TierFor(totalPotency + Math.Max(0, addedPotency));
        return next > TierFor(totalPotency) ? next : 0;
    }

    public static string NextTrialWarning(int totalPotency, int addedPotency)
    {
        int next = NextTierAfter(totalPotency, addedPotency);
        return next > 0 ? $"再浸泡将进入第{next}档试炼：{TrialDescription(next)}" : string.Empty;
    }

    /// <summary>The three trial stages do not stack: the highest reached stage applies.</summary>
    public static int BossHealthPercent(int tier) => Math.Clamp(tier, 0, MaxTier) * 5;

    public static int BossArtifact(int tier) => Math.Clamp(tier, 0, MaxTier);

    /// <summary>
    /// Text for the single trial stage that is currently active. Keep this in sync with
    /// CauldronTrials.ApplyPlayerTrial and ApplyToBoss: higher stages replace lower ones.
    /// </summary>
    public static string TrialDescription(int tier) => Math.Clamp(tier, 0, MaxTier) switch
    {
        1 => $"Boss生命值额外+{BossHealthPercent(1)}%，初始获得一层人工制品；你初始获得一层虚弱",
        2 => $"Boss生命值额外+{BossHealthPercent(2)}%，初始获得两层人工制品；你初始获得一层脆弱",
        3 => $"Boss生命值额外+{BossHealthPercent(3)}%，初始获得三层人工制品；你初始获得一层易伤",
        _ => string.Empty
    };

    /// <summary>Rounds up so a boss never gains less than the advertised percentage.</summary>
    public static decimal BossMaxHp(decimal baseMaxHp, int tier) =>
        Math.Ceiling(baseMaxHp * (100m + BossHealthPercent(tier)) / 100m);
}
