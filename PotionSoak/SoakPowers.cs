using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace PotionSoak;

public interface ISoakPower
{
    PowerModel IconPower { get; }
    IReadOnlyList<(string, string)> Localization { get; }
}

public abstract class SoakNextTurnPower : PowerModel, ISoakPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public abstract PowerModel IconPower { get; }
    public abstract IReadOnlyList<(string, string)> Localization { get; }
    protected abstract Task Grant(PlayerChoiceContext context, int amount);
    public override async Task AfterPlayerTurnStart(PlayerChoiceContext context, Player player)
    {
        if (player != Owner.Player || AmountOnTurnStart == 0) return;
        int amount = Amount;
        await PowerCmd.Remove(this);
        if (!Owner.IsDead) await Grant(context, amount);
    }
}

public sealed class SoakStrengthNextTurnPower : SoakNextTurnPower
{
    public override PowerModel IconPower => ModelDb.Power<StrengthPower>();
    public override IReadOnlyList<(string, string)> Localization => [("title", "浸泡·延迟力量"), ("description", "下个回合开始时获得{Amount}点力量。")];
    protected override async Task Grant(PlayerChoiceContext context, int amount) => await PowerCmd.Apply<StrengthPower>(context, Owner, amount, Owner, null);
}

public sealed class SoakDexterityNextTurnPower : SoakNextTurnPower
{
    public override PowerModel IconPower => ModelDb.Power<DexterityPower>();
    public override IReadOnlyList<(string, string)> Localization => [("title", "浸泡·延迟敏捷"), ("description", "下个回合开始时获得{Amount}点敏捷。")];
    protected override async Task Grant(PlayerChoiceContext context, int amount) => await PowerCmd.Apply<DexterityPower>(context, Owner, amount, Owner, null);
}

public sealed class SoakSoulNextTurnPower : SoakNextTurnPower
{
    public override PowerModel IconPower => ModelDb.Power<DrawCardsNextTurnPower>();
    public override IReadOnlyList<(string, string)> Localization => [("title", "浸泡·延迟灵魂"), ("description", "下个回合开始时将{Amount}张灵魂加入手牌。")];
    protected override async Task Grant(PlayerChoiceContext context, int amount)
    {
        if (Owner.CombatState is not null && Owner.Player is { } player) await Soul.CreateInHand(player, amount, Owner.CombatState, player);
    }
}

public sealed class SoakFocusNextTurnPower : SoakNextTurnPower
{
    public override PowerModel IconPower => ModelDb.Power<FocusPower>();
    public override IReadOnlyList<(string, string)> Localization => [("title", "浸泡·延迟集中"), ("description", "下个回合开始时获得{Amount}点集中。")];
    protected override async Task Grant(PlayerChoiceContext context, int amount) => await PowerCmd.Apply<FocusPower>(context, Owner, amount, Owner, null);
}

public sealed class SoakCapacityNextTurnPower : SoakNextTurnPower
{
    public override PowerModel IconPower => ModelDb.Power<LoopPower>();
    public override IReadOnlyList<(string, string)> Localization => [("title", "浸泡·延迟充能球栏位"), ("description", "下个回合开始时获得{Amount}个充能球栏位。")];
    protected override async Task Grant(PlayerChoiceContext context, int amount)
    {
        if (Owner.Player is { } player) await OrbCmd.AddSlots(player, amount);
    }
}

public sealed class SoakDistilledChaosNextTurnPower : PowerModel, ISoakPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public PowerModel IconPower => ModelDb.Power<DrawCardsNextTurnPower>();
    public IReadOnlyList<(string, string)> Localization =>
        [("title", "浸泡·下回合自动打出"), ("description", "下个回合开始时，自动打出你抽牌堆顶部的{Amount}张牌。")];
    public override async Task AfterAutoPrePlayPhaseEntered(PlayerChoiceContext choiceContext, Player player)
    {
        if (player != Owner.Player || AmountOnTurnStart == 0) return;
        int amount = Amount;
        await PowerCmd.Remove(this);
        if (!Owner.IsDead)
            await CardPileCmd.AutoPlayFromDrawPile(choiceContext, player, amount, CardPilePosition.Top, forceExhaust: false);
    }
}

public abstract class SoakDuplicatorPowerBase : PowerModel, ISoakPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public PowerModel IconPower => ModelDb.Power<DuplicationPower>();
    protected abstract int MaxCost { get; }
    public IReadOnlyList<(string, string)> Localization =>
        [("title", $"浸泡·复制（耗能≤{MaxCost}）"), ("description", $"本回合，你打出的下一张耗能不高于{MaxCost}的牌会额外打出一次。")];
    public override int ModifyCardPlayCount(CardModel card, Creature? target, int playCount) =>
        card.Owner.Creature == Owner && SoakEffects.DuplicationCost(card) <= MaxCost ? playCount + 1 : playCount;
    public override async Task AfterModifyingCardPlayCount(CardModel card) => await PowerCmd.Decrement(this);
    public override async Task AfterSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants)
    {
        if (participants.Contains(Owner)) await PowerCmd.Remove(this);
    }
}

public sealed class SoakDuplicatorPower : SoakDuplicatorPowerBase
{
    protected override int MaxCost => 1;
}

public sealed class SoakDuplicatorPlusPower : SoakDuplicatorPowerBase
{
    protected override int MaxCost => 2;
}

public abstract class SoakFairyGuardBase : PowerModel, ISoakPower
{
    public const decimal BaseBlockPercent = 12m;
    public const decimal UpgradedBlockPercent = 18m;

    // Counter stacking shares one expiry and one charge per lethal hit. Upgraded
    // charges are consumed first; every charge grants block from its own tier.
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public PowerModel IconPower => ModelDb.Power<BufferPower>();
    public abstract IReadOnlyList<(string, string)> Localization { get; }
    public override async Task AfterPlayerTurnStartEarly(PlayerChoiceContext context, Player player)
    {
        if (player == Owner.Player) await PowerCmd.Remove(this);
    }
    public static decimal BlockAmount(int maxHp, bool upgraded) =>
        Math.Floor(Math.Max(0, maxHp) * (upgraded ? UpgradedBlockPercent : BaseBlockPercent) / 100m);
    protected async Task PreserveAtOne(Creature creature, bool upgraded)
    {
        if (creature != Owner) return;
        await CreatureCmd.Heal(creature, Math.Max(0m, 1m - creature.CurrentHp));
        decimal block = BlockAmount(Owner.MaxHp, upgraded);
        if (block > 0m) await CreatureCmd.GainBlock(Owner, block, ValueProp.Unpowered, null);
        await PowerCmd.Decrement(this);
    }
}

public sealed class SoakFairyGuardPower : SoakFairyGuardBase
{
    public override IReadOnlyList<(string, string)> Localization =>
        [("title", "浸泡·瓶中精灵"), ("description", "在你的下个回合开始前，接下来{Amount}次受到致命伤害时，将生命值保留在1点；每次触发时获得相当于最大生命值12%的格挡。")];
    public override bool ShouldDie(Creature creature) =>
        creature != Owner || Owner.GetPower<SoakFairyGuardPlusPower>() is not null;
    public override Task AfterPreventingDeath(Creature creature) => PreserveAtOne(creature, false);
}

public sealed class SoakFairyGuardPlusPower : SoakFairyGuardBase
{
    public override IReadOnlyList<(string, string)> Localization =>
        [("title", "浸泡·瓶中精灵+"), ("description", "在你的下个回合开始前，接下来{Amount}次受到致命伤害时，将生命值保留在1点；每次触发时获得相当于最大生命值18%的格挡。")];
    public override bool ShouldDie(Creature creature) => creature != Owner;
    public override Task AfterPreventingDeath(Creature creature) => PreserveAtOne(creature, true);
}

public abstract class SoakSoldiersStewPowerBase : PowerModel, ISoakPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public PowerModel IconPower => ModelDb.Power<SwordSagePower>();
    public abstract IReadOnlyList<(string, string)> Localization { get; }
    public override Task AfterPowerAmountChanged(PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource)
    {
        if (power != this) return Task.CompletedTask;
        foreach (var card in Owner.Player?.PlayerCombatState?.AllCards ?? Array.Empty<CardModel>())
            AddReplay(card, (int)amount);
        return Task.CompletedTask;
    }
    public override Task AfterCardEnteredCombat(CardModel card)
    {
        if (!card.IsClone) AddReplay(card, Amount);
        return Task.CompletedTask;
    }
    public override Task AfterRemoved(Creature oldOwner)
    {
        foreach (var card in oldOwner.Player?.PlayerCombatState?.AllCards ?? Array.Empty<CardModel>())
            AddReplay(card, -Amount);
        return Task.CompletedTask;
    }
    public override async Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (ExpiresOn(cardPlay)) await PowerCmd.Remove(this);
    }
    protected abstract bool ExpiresOn(CardPlay cardPlay);
    private void AddReplay(CardModel card, int amount)
    {
        if (amount == 0 || card.Owner != Owner.Player || !card.Tags.Contains(CardTag.Strike)) return;
        card.BaseReplayCount += amount;
    }
}

public sealed class SoakSoldiersStewPower : SoakSoldiersStewPowerBase
{
    public override IReadOnlyList<(string, string)> Localization =>
        [("title", "浸泡·士兵炖汤"), ("description", "本场战斗中，所有名字含“打击”的牌获得重放：{Amount}。当你打出非攻击牌时失效。")];
    protected override bool ExpiresOn(CardPlay cardPlay) =>
        cardPlay.Card.Owner.Creature == Owner && cardPlay.Card.Type != CardType.Attack;
}

public sealed class SoakSoldiersStewPlusPower : SoakSoldiersStewPowerBase
{
    public override IReadOnlyList<(string, string)> Localization =>
        [("title", "浸泡·士兵炖汤+"), ("description", "本场战斗中，所有名字含“打击”的牌获得重放：{Amount}。当你打出不含“打击”的攻击牌时失效。")];
    protected override bool ExpiresOn(CardPlay cardPlay) =>
        cardPlay.Card.Owner.Creature == Owner && cardPlay.Card.Type == CardType.Attack &&
        !cardPlay.Card.Tags.Contains(CardTag.Strike);
}

public sealed class SoakProtectionPower : PowerModel, ISoakPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public PowerModel IconPower => ModelDb.Power<BufferPower>();
    public IReadOnlyList<(string, string)> Localization => [("title", "浸泡·幸运庇护"), ("description", "下个回合开始前，受到敌人的伤害减少{Amount}%。")];
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props, Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
        => target == Owner && dealer?.Side == CombatSide.Enemy ? 1m - Amount / 100m : 1m;
    public override async Task AfterPlayerTurnStartEarly(PlayerChoiceContext context, Player player)
    {
        if (player == Owner.Player && AmountOnTurnStart != 0) await PowerCmd.Remove(this);
    }
}

public sealed class SoakWeaknessPower : PowerModel, ISoakPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public PowerModel IconPower => ModelDb.Power<WeakPower>();
    public IReadOnlyList<(string, string)> Localization => [("title", "浸泡·强化虚弱"), ("description", "下个回合开始前，有虚弱状态的敌人造成的攻击伤害降低40%。")];
    public override async Task AfterPlayerTurnStartEarly(PlayerChoiceContext context, Player player)
    {
        if (player == Owner.Player && AmountOnTurnStart != 0) await PowerCmd.Remove(this);
    }
}

public sealed class SoakVulnerabilityPower : PowerModel, ISoakPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public PowerModel IconPower => ModelDb.Power<VulnerablePower>();
    public IReadOnlyList<(string, string)> Localization => [("title", "浸泡·强化易伤"), ("description", "本回合，有易伤状态的敌人受到的攻击伤害增加75%。")];
    public override async Task AfterSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side == Owner.Side) await PowerCmd.Remove(this);
    }
}

public sealed class SoakTemporaryThornsPower : PowerModel, ISoakPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public PowerModel IconPower => ModelDb.Power<ThornsPower>();
    public IReadOnlyList<(string, string)> Localization => [("title", "浸泡·临时荆棘"), ("description", "本回合结束时失去{Amount}点荆棘。")];
    public override async Task AfterSideTurnEnd(PlayerChoiceContext context, CombatSide side, IEnumerable<Creature> participants)
    {
        if (side != Owner.Side) return;
        int amount = Amount;
        await PowerCmd.Remove(this);
        if (Owner.GetPower<ThornsPower>() is { } thorns)
            await PowerCmd.ModifyAmount(context, thorns, -Math.Min(amount, thorns.Amount), Owner, null);
    }
}

public sealed class SoakTemporarySlipperyPower : PowerModel, ISoakPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public PowerModel IconPower => ModelDb.Power<SlipperyPower>();
    public IReadOnlyList<(string, string)> Localization => [("title", "浸泡·临时滑溜"), ("description", "下个回合开始时失去{Amount}层滑溜。")];
    public override async Task AfterPlayerTurnStartEarly(PlayerChoiceContext context, Player player)
    {
        if (player != Owner.Player) return;
        int amount = Amount;
        await PowerCmd.Remove(this);
        if (Owner.GetPower<SlipperyPower>() is { } slippery)
            await PowerCmd.ModifyAmount(context, slippery, -Math.Min(amount, slippery.Amount), Owner, null);
    }
}

public sealed class SoakTemporaryDexterityLossPower : PowerModel, ISoakPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public PowerModel IconPower => ModelDb.Power<DexterityPower>();
    public IReadOnlyList<(string, string)> Localization => [("title", "浸泡·临时敏捷流失"), ("description", "下个回合开始时失去{Amount}点敏捷。")];
    public override async Task AfterPlayerTurnStartEarly(PlayerChoiceContext context, Player player)
    {
        if (player != Owner.Player) return;
        int amount = Amount;
        await PowerCmd.Remove(this);
        if (!Owner.IsDead) await PowerCmd.Apply<DexterityPower>(context, Owner, -amount, Owner, null);
    }
}

// Change the native multiplier itself so Weak/Vulnerable are not applied twice,
// and preserve stronger native relic/power modifications.
[HarmonyPatch(typeof(WeakPower), nameof(WeakPower.ModifyDamageMultiplicative))]
internal static class SoakWeakMultiplierPatch
{
    private static void Postfix(WeakPower __instance, Creature? dealer, ValueProp props, ref decimal __result)
    {
        if (dealer == __instance.Owner && dealer.Side == CombatSide.Enemy && props.IsPoweredAttack() &&
            dealer.CombatState?.Players.Any(p => p.Creature.HasPower<SoakWeaknessPower>()) == true)
            __result = Math.Min(__result, 0.6m);
    }
}

[HarmonyPatch(typeof(VulnerablePower), nameof(VulnerablePower.ModifyDamageMultiplicative))]
internal static class SoakVulnerableMultiplierPatch
{
    private static void Postfix(VulnerablePower __instance, Creature? target, ValueProp props, ref decimal __result)
    {
        if (target == __instance.Owner && target.Side == CombatSide.Enemy && props.IsPoweredAttack() &&
            target.CombatState?.Players.Any(p => p.Creature.HasPower<SoakVulnerabilityPower>()) == true)
            __result = Math.Max(__result, 1.75m);
    }
}

// Each source has its own duration, so two soaks grant +2 for two turns,
// instead of incorrectly extending a single +1 effect to four turns.
public sealed class SoakClarityPower : PowerModel, ISoakPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;
    public PowerModel IconPower => ModelDb.Power<ClarityPower>();
    public IReadOnlyList<(string, string)> Localization => [("title", "浸泡·明晰"), ("description", "接下来{Amount}个回合开始时额外抽1张牌。")];
    public override decimal ModifyHandDraw(Player player, decimal count) => player == Owner.Player ? count + 1 : count;
    public override async Task AfterSideTurnStart(CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        if (participants.Contains(Owner)) await PowerCmd.Decrement(this);
    }
}

public sealed class SoakRadiancePower : PowerModel, ISoakPower
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override PowerInstanceType InstanceType => PowerInstanceType.Instanced;
    public PowerModel IconPower => ModelDb.Power<RadiancePower>();
    public IReadOnlyList<(string, string)> Localization => [("title", "浸泡·明耀"), ("description", "接下来{Amount}个回合开始时额外获得1点能量。")];
    public override async Task AfterEnergyReset(Player player)
    {
        if (player != Owner.Player) return;
        await PlayerCmd.GainEnergy(1, player);
        await PowerCmd.Decrement(this);
    }
}
