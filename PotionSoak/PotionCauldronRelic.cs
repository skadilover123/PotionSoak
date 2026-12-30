using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using MegaCrit.Sts2.Core.Unlocks;

namespace PotionSoak;

/// <summary>
/// Starting relic. The cauldron owns the rest-site soak allowance and remembers the
/// total potency brewed into cards, which drives the escalating combat trials.
/// </summary>
public sealed class PotionCauldronRelic : RelicModel
{
    private int _totalPotency;

    public static string TitleForLanguage(string language) =>
        language is "zhs" or "zht" ? "药水锅" : "Potion Cauldron";

    public const string DescriptionTemplate =
        "每进入新的章节，药力上限 +1（当前 {capacity}）。\n" +
        "每一次到休息处时，药力补充至上限。\n" +
        "你可在休息处消耗药水浸泡牌；药水越稀有，消耗的药力越多。{trial}";

    public override RelicRarity Rarity => RelicRarity.Starter;
    public override bool ShowCounter => true;
    public override int DisplayAmount => Math.Max(0, TotalPotency);

    [SavedProperty]
    public int TotalPotency
    {
        get => _totalPotency;
        set
        {
            AssertMutable();
            _totalPotency = Math.Max(0, value);
        }
    }

    public int CurrentActIndex => Math.Max(0, Owner?.RunState?.CurrentActIndex ?? 0);
    public int CurrentCapacity => CauldronRules.CapacityForAct(CurrentActIndex);
    public int CurrentTier => CauldronRules.TierFor(TotalPotency);

    /// <summary>Called only after the potion has actually been consumed.</summary>
    public void AddPotency(int amount)
    {
        if (amount <= 0) return;
        AssertMutable();
        TotalPotency += amount;
        InvokeDisplayAmountChanged();
    }

    public override async Task BeforeCombatStart()
    {
        var player = Owner;
        var combat = player?.Creature?.CombatState;
        if (player is null || combat is null || player.Creature.IsDead) return;

        var context = new ThrowingPlayerChoiceContext();
        await CauldronTrials.ApplyPlayerTrial(context, player, CurrentTier);

        if (combat.Encounter is not { RoomType: RoomType.Boss }) return;
        // The same boss is shared by the party. Use the highest trial reached by any
        // player so one relic cannot demand a weaker version after another claimed it.
        int partyTier = combat.Players
            .Select(p => p.GetRelic<PotionCauldronRelic>())
            .OfType<PotionCauldronRelic>()
            .Select(r => CauldronRules.TierFor(r.TotalPotency))
            .DefaultIfEmpty(0)
            .Max();
        if (partyTier > 0) await CauldronTrials.ApplyBossTrial(context, combat, partyTier);
    }
}

/// <summary>Adds the starter relic to local runs and legacy saves, but trusts multiplayer snapshots.</summary>
[HarmonyPatch(typeof(Player), "PopulateRelics")]
internal static class CauldronStarterRelicPatch
{
    private static void Postfix(Player __instance, bool silent)
    {
        // SyncWithSerializedPlayer also calls PopulateRelics, with silent = true.
        // Adding a local-only relic there would diverge from a host without this mod.
        if (silent || __instance.GetRelic<PotionCauldronRelic>() is not null) return;
        var relic = ModelDb.Relic<PotionCauldronRelic>().ToMutable();
        relic.FloorAddedToDeck = 1;
        __instance.AddRelicInternal(relic, -1, true);
        SaveManager.Instance?.MarkRelicAsSeen(relic);
    }
}

/// <summary>RelicModel.DynamicDescription is not virtual, so supply the live counters here.</summary>
[HarmonyPatch(typeof(RelicModel), nameof(RelicModel.DynamicDescription), MethodType.Getter)]
internal static class CauldronRelicDescriptionPatch
{
    private static bool Prefix(RelicModel __instance, ref LocString __result)
    {
        if (__instance is not PotionCauldronRelic relic) return true;
        var text = new LocString("relics", relic.Id.Entry + ".description");
        text.Add("capacity", relic.CurrentCapacity);
        text.Add("potency", relic.TotalPotency);
        int tier = relic.CurrentTier;
        // Keep the base text free of a trailing blank line when no trial is active.
        text.Add("trial", tier > 0 ? "\n" + CauldronRules.TrialDescription(tier) : string.Empty);
        __result = text;
        return false;
    }
}

[HarmonyPatch(typeof(RelicModel), "get_Icon")]
internal static class CauldronRelicIconPatch
{
    private static bool Prefix(RelicModel __instance, ref Godot.Texture2D __result)
    {
        if (__instance is not PotionCauldronRelic || CauldronArt.Icon is not { } icon) return true;
        __result = icon;
        return false;
    }
}

[HarmonyPatch(typeof(RelicModel), "get_IconOutline")]
internal static class CauldronRelicOutlinePatch
{
    private static bool Prefix(RelicModel __instance, ref Godot.Texture2D __result)
    {
        if (__instance is not PotionCauldronRelic || CauldronArt.Outline is not { } outline) return true;
        __result = outline;
        return false;
    }
}

[HarmonyPatch(typeof(RelicModel), "get_BigIcon")]
internal static class CauldronRelicBigIconPatch
{
    private static bool Prefix(RelicModel __instance, ref Godot.Texture2D __result)
    {
        if (__instance is not PotionCauldronRelic || CauldronArt.Icon is not { } icon) return true;
        __result = icon;
        return false;
    }
}

/// <summary>
/// The inspector builds its unlocked set from native relic pools. Our starter
/// relic deliberately stays out of those drop pools, so expose it here only:
/// it must not require a timeline epoch and must not enter random rewards.
/// </summary>
[HarmonyPatch(typeof(UnlockState), nameof(UnlockState.Relics), MethodType.Getter)]
internal static class CauldronRelicUnlockedForInspectPatch
{
    private static void Postfix(ref IEnumerable<RelicModel> __result)
    {
        var relic = ModelDb.Relic<PotionCauldronRelic>();
        if (!__result.Contains(relic))
            __result = __result.Concat(new[] { relic });
    }
}
