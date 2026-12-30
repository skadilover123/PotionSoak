using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Extensions;

namespace PotionSoak;

public sealed class SoakRestSiteOption(Player owner) : RestSiteOption(owner)
{
    public override string OptionId => "POTION_SOAK";
    public string CustomIconPath => SoakRestArt.PortraitPath;
    public override IEnumerable<string> AssetPaths => [CustomIconPath];

    public override LocString Description
    {
        get
        {
            var text = new LocString("rest_site_ui", IsEnabled
                ? "OPTION_POTION_SOAK.description"
                : "OPTION_POTION_SOAK.descriptionDisabled");
            if (IsEnabled)
            {
                var relic = Relic;
                int capacity = relic?.CurrentCapacity ?? CauldronRules.BaseCapacity;
                text.Add("capacity", capacity);
                // Preview the strongest affordable potion; the picker still gives
                // the exact warning for each potion the player actually selects.
                int maxCost = AvailablePotions()
                    .Select(CauldronRules.Potency)
                    .Where(cost => cost <= capacity)
                    .DefaultIfEmpty(0).Max();
                string warning = relic is null ? "" : CauldronRules.NextTrialWarning(relic.TotalPotency, maxCost);
                text.Add("nextTrial", warning.Length > 0 ? "\n" + warning : string.Empty);
            }
            return text;
        }
    }

    private PotionCauldronRelic? Relic => Owner.GetRelic<PotionCauldronRelic>();
    public override bool IsEnabled => Relic is not null && Owner.Deck.Cards.Any(CanSoak) &&
        AvailablePotions().Any(p => CauldronRules.Potency(p) <= Relic.CurrentCapacity);
    // Shared by OnSelect's return value and the picker hint so the warning text
    // never claims a rest action will be consumed when the loop will return false.
    public static bool RestActionConsumed(int completed) => completed > 0;

    private static bool CanSoak(CardModel card) => SoakCatalog.All[0].Enchantment.CanEnchant(card);
    private List<PotionModel> AvailablePotions() => Owner.PotionSlots.OfType<PotionModel>()
        .Where(p => !p.IsQueued && SoakCatalog.Find(p) is not null).ToList();

    public override async Task<bool> OnSelect()
    {
        var relic = Relic;
        if (relic is null) return false;
        int completed = 0;
        int spent = 0;
        while (true)
        {
            var potions = AvailablePotions();
            var cards = Owner.Deck.Cards.Where(CanSoak).ToList();
            int capacity = relic.CurrentCapacity;
            int remaining = capacity - spent;
            if (cards.Count == 0 || remaining <= 0 ||
                !potions.Any(p => CauldronRules.Potency(p) <= remaining)) break;

            var (selected, index) = await Choose(potions, cards, completed, capacity, spent, relic.TotalPotency);
            if (selected is null || index < 0) break;
            if (index >= potions.Count) throw new InvalidOperationException("Invalid synchronized potion choice.");
            var potion = potions[index];
            var definition = SoakCatalog.Find(potion)!;
            int cost = CauldronRules.Potency(potion);
            if (cost > capacity - spent)
                throw new InvalidOperationException("Selected potion exceeds the cauldron's remaining potency.");
            if (Owner.GetPotionSlotIndex(potion) < 0 || potion.IsQueued ||
                !Owner.Deck.Cards.Contains(selected) || !CanSoak(selected)) continue;
            CardCmd.Enchant(definition.Enchantment.ToMutable(), selected, 1);
            potion.RemoveBeforeUse();
            relic.AddPotency(cost);
            completed++;
            spent += cost;
            // Let the native preview animate while the next selection opens.
            CardCmd.Preview(selected, 0f);
        }
        return RestActionConsumed(completed);
    }

    private async Task<(CardModel? Card, int PotionIndex)> Choose(
        IReadOnlyList<PotionModel> potions, IReadOnlyList<CardModel> cards, int completed,
        int capacity, int spent, int totalPotency)
    {
        var sync = RunManager.Instance.PlayerChoiceSynchronizer;
        uint choice = sync.ReserveChoiceId(Owner);
        if (LocalContext.IsMe(Owner) &&
            RunManager.Instance.NetService.Type != MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType.Replay)
        {
            var result = await PotionPicker.Show(cards, potions, completed, capacity, spent, totalPotency);
            int cardIndex = result.Card is null ? -1 : Owner.Deck.Cards.IndexOf(result.Card);
            sync.SyncLocalChoice(Owner, choice,
                PlayerChoiceResult.FromIndexes([result.PotionIndex, cardIndex]));
            return result;
        }
        var remote = (await sync.WaitForRemoteChoice(Owner, choice)).AsIndexes().ToArray();
        if (remote.Length != 2) throw new InvalidOperationException("Invalid synchronized soak choice.");
        if (remote[0] < 0 || remote[1] < 0) return (null, -1);
        if (remote[0] >= potions.Count || remote[1] >= Owner.Deck.Cards.Count)
            throw new InvalidOperationException("Invalid synchronized soak indexes.");
        var card = Owner.Deck.Cards[remote[1]];
        if (!cards.Contains(card)) throw new InvalidOperationException("Synchronized card cannot be soaked.");
        return (card, remote[0]);
    }
}
