using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace PotionSoak;

public abstract class SoakAttackMultiplierPower : PowerModel, ISoakPower
{
    private sealed class Data { public CardPlay? Play; }
    protected override object InitInternalData() => new Data();
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public abstract decimal Multiplier { get; }
    public PowerModel IconPower => ModelDb.Power<MegaCrit.Sts2.Core.Models.Powers.GigantificationPower>();
    public IReadOnlyList<(string, string)> Localization =>
    [
        ("title", "浸泡·超巨化"),
        ("description", "接下来{Amount}张攻击牌造成" + Multiplier + "倍伤害。")
    ];
    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if (cardPlay.Player.Creature == Owner && cardPlay.Card.Type == CardType.Attack)
            GetInternalData<Data>().Play ??= cardPlay;
        return Task.CompletedTask;
    }
    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (dealer != Owner || cardSource?.Type != CardType.Attack || !props.IsPoweredAttack()) return 1m;
        var active = GetInternalData<Data>().Play;
        return active is null || cardPlay == active ? Multiplier : 1m;
    }
    public override async Task AfterCardPlayed(PlayerChoiceContext context, CardPlay cardPlay)
    {
        if (GetInternalData<Data>().Play == cardPlay)
        {
            GetInternalData<Data>().Play = null;
            await PowerCmd.Decrement(this);
        }
    }
}


public sealed class SoakGigantificationPower : SoakAttackMultiplierPower { public override decimal Multiplier => 1.5m; }
public sealed class SoakGreaterGigantificationPower : SoakAttackMultiplierPower { public override decimal Multiplier => 2m; }
