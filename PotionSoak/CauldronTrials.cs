using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;

namespace PotionSoak;

/// <summary>Applies the non-stacking combat trial selected by the cauldron's current tier.</summary>
internal static class CauldronTrials
{
    public static async Task ApplyPlayerTrial(PlayerChoiceContext context, Player player, int tier)
    {
        var creature = player.Creature;
        if (creature.IsDead || tier <= 0 || tier > CauldronRules.MaxTier) return;
        // Exactly one debuff: Weak at 6, Frail at 12, Vulnerable at 18. Higher tiers
        // do not also add the lower-tier debuffs.
        switch (tier)
        {
            case 1:
                await PowerCmd.Apply<WeakPower>(context, creature, 1m, creature, null);
                break;
            case 2:
                await PowerCmd.Apply<FrailPower>(context, creature, 1m, creature, null);
                break;
            case 3:
                await PowerCmd.Apply<VulnerablePower>(context, creature, 1m, creature, null);
                break;
        }
    }

    public static async Task ApplyBossTrial(PlayerChoiceContext context, ICombatState combat, int tier)
    {
        if (tier <= 0) return;
        foreach (var enemy in combat.Enemies.ToList())
        {
            // Boss rooms can contain secondary creatures with MinionPower (for example
            // Queen's TorchHeadAmalgams or KinFollowers). The trial is for the boss
            // itself (including multi-part primary bosses), not its attendants.
            if (enemy.IsDead || enemy.IsSecondaryEnemy || enemy.GetPower<CauldronTrialPower>() is not null) continue;
            await ApplyToBoss(context, enemy, Math.Clamp(tier, 1, CauldronRules.MaxTier));
        }
    }

    private static async Task ApplyToBoss(PlayerChoiceContext context, Creature enemy, int tier)
    {
        // The marker is harmless and invisible. It both makes this application
        // idempotent and survives The Experiment's phase changes to carry the tier
        // and the original max HP into each new body.
        var marker = await PowerCmd.Apply<CauldronTrialPower>(context, enemy, tier, enemy, null);
        if (marker is null) return;
        marker.HandledPhases = 1;
        marker.BaseMaxHp = decimal.ToInt32(enemy.MaxHp);

        await ApplyHealthBonus(enemy, marker);
        bool experiment = enemy.Monster is TestSubject;
        // The Experiment receives one Artifact per eligible phase instead of all
        // layers at once because each body loses its powers on death.
        if (experiment)
            await EnsureArtifact(context, enemy, 1);
        else
            await PowerCmd.Apply<ArtifactPower>(context, enemy, CauldronRules.BossArtifact(tier), enemy, null);
    }

    internal static async Task EnsureArtifact(PlayerChoiceContext context, Creature enemy, int desired)
    {
        if (desired <= 0 || enemy.IsDead) return;
        var existing = enemy.GetPower<ArtifactPower>();
        if (existing is null || existing.Amount < desired)
            await PowerCmd.Apply<ArtifactPower>(context, enemy, desired - (existing?.Amount ?? 0), enemy, null);
    }

    /// <summary>
    /// Raises max HP by the tier percentage of the phase's original max HP, then
    /// heals the added capacity so a full-health boss stays full (and missing HP
    /// stays missing). Calling this for a later phase never stacks the percentage.
    /// </summary>
    internal static async Task ApplyHealthBonus(Creature enemy, CauldronTrialPower marker)
    {
        if (enemy.IsDead || marker.BaseMaxHp <= 0 || marker.Amount <= 0) return;
        decimal boosted = CauldronRules.BossMaxHp(marker.BaseMaxHp, marker.Amount);
        if (boosted <= enemy.MaxHp) return;
        decimal gained = boosted - enemy.MaxHp;
        await CreatureCmd.SetMaxHp(enemy, boosted);
        if (!enemy.IsDead && gained > 0) await CreatureCmd.Heal(enemy, gained);
    }
}
