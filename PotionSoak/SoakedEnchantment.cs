using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace PotionSoak;

// The native enchantment slot supplies persistence, copying and mutual exclusion.
// Each potion has a stable model id, so there is no dependence on inventory ordering.
public abstract class SoakedEnchantment : EnchantmentModel
{
    private bool _used;
    public abstract SoakDefinition Definition { get; }
    public bool Used => _used;
    public string CurrentEffect => Definition.EffectFor(HasCard && Card.IsUpgraded);
    public virtual string TriggerText => "你第一次打出时";
    public override bool HasExtraCardText => true;
    // Soaking is permanent behavior, not a conditional reward that should
    // advertise the card as especially playable.
    public override bool ShouldGlowGold => false;
    public List<(string, string)> Localization =>
    [
        ("title", "浸泡"),
        ("description", TriggerText + "，{SoakEffect}\n无法与附魔共存，无法重复浸泡。"),
        ("extraCardText", TriggerText + "，{SoakEffect}")
    ];

    public override Task BeforeCombatStart()
    {
        ResetUsed();
        return Task.CompletedTask;
    }

    protected void ResetUsed()
    {
        _used = false;
        Status = EnchantmentStatus.Normal;
    }

    public void InheritTo(CardModel replacement)
    {
        if (ReferenceEquals(replacement, Card)) return;
        if (replacement.Enchantment is SoakedEnchantment existing &&
            existing.GetType() == GetType() && existing.Amount == Amount && existing.Used == Used) return;

        // A transform continues the original card's soak, including its spent
        // state. Copies keep the enchantment's Used flag through the native
        // DeepCloneFields path; BeforeCombatStart resets combat instances.
        var inherited = (SoakedEnchantment)Definition.Enchantment.ToMutable();
        inherited._used = _used;
        inherited.Status = _used ? EnchantmentStatus.Disabled : EnchantmentStatus.Normal;
        replacement.ClearEnchantmentInternal();
        replacement.EnchantInternal(inherited, Amount);
    }

    public override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay? cardPlay)
    {
        if (_used || cardPlay is null || cardPlay.Card != Card) return;
        // Mark before awaiting: effects may themselves draw or auto-play this card.
        _used = true;
        // Native status events refresh every visible instance of this card,
        // including discard/draw pile views created after the first play.
        Status = EnchantmentStatus.Disabled;
        await SoakEffects.Apply(Definition, choiceContext, cardPlay);
    }
}
