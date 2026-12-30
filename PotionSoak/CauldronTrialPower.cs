using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace PotionSoak;

/// <summary>
/// Invisible, unsaved-to-tooltip boss bookkeeping. Amount is the cauldron tier
/// (1..3); HandledPhases records which Test Subject phase already received its trial.
/// </summary>
public sealed class CauldronTrialPower : PowerModel, ISoakPower
{
    private int _baseMaxHp;
    private int _handledPhases = 1;

    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    protected override bool IsVisibleInternal => false;
    public override bool ShouldPowerBeRemovedAfterOwnerDeath() => false;
    public PowerModel IconPower => ModelDb.Power<ArtifactPower>();
    public IReadOnlyList<(string, string)> Localization =>
        [("title", "陶锅试炼"), ("description", "Boss 已接受 Potion Cauldron 的试炼。")];

    // This is the best tier a boss was created with; it is never incremented by
    // another trial application or by a new Experiment phase.
    [SavedProperty]
    public int BaseMaxHp
    {
        get => _baseMaxHp;
        set
        {
            AssertMutable();
            _baseMaxHp = Math.Max(0, value);
        }
    }

    [SavedProperty]
    public int HandledPhases
    {
        get => _handledPhases;
        set
        {
            AssertMutable();
            _handledPhases = Math.Clamp(value, 1, CauldronRules.MaxTier);
        }
    }

    public override async Task AfterSideTurnStart(
        CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (side != CombatSide.Player || Owner.IsDead || Owner.CombatState is null) return;
        if (Owner.Monster is not TestSubject subject) return;

        int phase = CurrentExperimentPhase(subject);
        if (phase <= HandledPhases) return;
        HandledPhases = phase;

        var context = new ThrowingPlayerChoiceContext();
        // Revive replaces the body with a fresh native maximum HP, so calculate
        // each phase's percentage from that phase's own starting value.
        BaseMaxHp = decimal.ToInt32(Owner.MaxHp);
        // 1 Artifact at tier 1 (phase 1); 2 at tier 2 (phases 1 and 2);
        // 3 at tier 3 (every phase). Each revived phase is a fresh body, so give
        // that body exactly one layer when its phase is within the tier.
        if (Amount >= phase) await CauldronTrials.EnsureArtifact(context, Owner, 1);
        await CauldronTrials.ApplyHealthBonus(Owner, this);
    }

    private static int CurrentExperimentPhase(TestSubject subject)
    {
        var field = Compatibility.FindField(typeof(TestSubject), "_respawns", typeof(int));
        if (field is null)
        {
            Compatibility.WarnOnce("trial-experiment-field",
                "TestSubject._respawns 缺失或类型改变", Compatibility.ExperimentFallback);
            return 1;
        }
        int respawns = field.GetValue(subject) is int value ? value : 0;
        return Math.Clamp(1 + respawns, 1, CauldronRules.MaxTier);
    }
}
