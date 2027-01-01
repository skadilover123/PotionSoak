using System.Reflection;
using System.Runtime.ExceptionServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace PotionSoak;

public static class SoakEffects
{
    private static readonly Dictionary<Type, MethodInfo> UseMethods = new();

    public static async Task Apply(SoakDefinition definition, PlayerChoiceContext context, CardPlay play, bool? upgradedOverride = null)
    {
        var player = play.Player;
        var self = player.Creature;
        if (self.IsDead || self.CombatState is null) return;
        bool up = upgradedOverride ?? play.Card.IsUpgraded;
        switch (definition.Id)
        {
            case 20:
            case 21:
            case 26:
                if (up)
                {
                    if (definition.Id == 21) await PowerCmd.Apply<DexterityPower>(context, self, 1, self, null);
                    else await PowerCmd.Apply<StrengthPower>(context, self, 1, self, null);
                }
                else if (definition.Id == 21) await PowerCmd.Apply<SoakDexterityNextTurnPower>(context, self, 1, self, null);
                else await PowerCmd.Apply<SoakStrengthNextTurnPower>(context, self, 1, self, null);
                return;
            case 28 when !up:
                await PowerCmd.Apply<EnergyNextTurnPower>(context, self, 1, self, null);
                return;
            case 29:
                await UseNative(definition, context, play, NativeValues(29, up));
                if (up && !self.IsDead) await PowerCmd.Apply<StarNextTurnPower>(context, self, 1, self, null);
                return;
            case 23 when !up:
                await PowerCmd.Apply<SoakFocusNextTurnPower>(context, self, 1, self, null);
                return;
            case 31 when !up:
                await PowerCmd.Apply<SoakCapacityNextTurnPower>(context, self, 1, self, null);
                return;
            case 61:
            case 62:
                await UseNative(definition, context, play, NativeValues(definition.Id, up));
                if (up && !self.IsDead)
                {
                    if (definition.Id == 61) await PowerCmd.Apply<SoakWeaknessPower>(context, self, 1, self, null);
                    else await PowerCmd.Apply<SoakVulnerabilityPower>(context, self, 1, self, null);
                }
                return;
            case 33:
                foreach (var drawn in await CardPileCmd.Draw(context, 1, player))
                    if (up) CardCmd.ApplySingleTurnRetain(drawn);
                return;
            case 10:
                await CreatureCmd.GainBlock(self, Math.Floor(self.Block * (up ? 1m : 0.5m)), ValueProp.Unpowered, null);
                return;
            case 11:
                await PowerCmd.Apply<ThornsPower>(context, self, up ? 3 : 1, self, null);
                if (up) await PowerCmd.Apply<SoakTemporaryThornsPower>(context, self, 2, self, null);
                return;
            case 34:
                if (up) await PowerCmd.Apply<SoakClarityPower>(context, self, 2, self, null);
                else await PowerCmd.Apply<DrawCardsNextTurnPower>(context, self, 1, self, null);
                return;
            case 30:
                if (up) await PowerCmd.Apply<SoakRadiancePower>(context, self, 2, self, null);
                else await PowerCmd.Apply<EnergyNextTurnPower>(context, self, 1, self, null);
                return;
            case 46:
                int upgradeCount = Math.Min(up ? 2 : 1, PileType.Hand.GetPile(player).Cards.Count(c => c.IsUpgradable));
                if (upgradeCount > 0)
                    foreach (var card in (await CardSelectCmd.FromHand(context, player,
                        new CardSelectorPrefs(CardSelectorPrefs.UpgradeSelectionPrompt, upgradeCount), c => c.IsUpgradable, play.Card)).ToList())
                        CardCmd.Upgrade(card);
                return;
            case 35 when !up:
                int retainCount = Math.Min(2, PileType.Hand.GetPile(player).Cards.Count);
                if (retainCount > 0)
                    foreach (var card in await CardSelectCmd.FromHand(context, player,
                        new CardSelectorPrefs(Prompt("POTION_SOAK_RETAIN"), retainCount), null, play.Card))
                        CardCmd.ApplySingleTurnRetain(card);
                return;
            case 36:
                await ExhaustHand(context, play, up ? 2 : 1);
                return;
            case 47:
                foreach (var shiv in await Shiv.CreateInHand(player, 1, self.CombatState, player))
                {
                    CardCmd.Upgrade(shiv);
                    if (up) CardCmd.Enchant<Inky>(shiv, 1);
                }
                return;
            case 24:
                if (up) await PowerCmd.Apply<SoakGreaterGigantificationPower>(context, self, 1, self, null);
                else await PowerCmd.Apply<SoakGigantificationPower>(context, self, 1, self, null);
                return;
            case 66:
                var choices = PotionFactory.GetPotionOptions(player).Where(p => p.CanBeGeneratedInCombat)
                    .Select(SoakCatalog.Find).OfType<SoakDefinition>().Where(d => d.Id != 32).ToList();
                if (choices.Count > 0)
                    await Apply(choices[player.RunState.Rng.CombatPotionGeneration.NextInt(choices.Count)], context, play, up);
                return;
            case 67:
                if (up && !self.IsDead)
                    await PowerCmd.Apply<SoakDistilledChaosNextTurnPower>(context, self, 1, self, null);
                await CardPileCmd.AutoPlayFromDrawPile(context, player, 1, CardPilePosition.Top, forceExhaust: false);
                return;
            case 50:
                var generated = CardFactory.GetDistinctForCombat(player,
                    ModelDb.CardPool<ColorlessCardPool>().GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint),
                    1, player.RunState.Rng.CombatCardGeneration);
                foreach (var card in generated)
                {
                    CardCmd.Upgrade(card);
                    if (up) card.SetToFreeThisTurn();
                    await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
                }
                return;
            case 51:
                if (up) await Soul.CreateInHand(player, 1, self.CombatState, player);
                else await PowerCmd.Apply<SoakSoulNextTurnPower>(context, self, 1, self, null);
                return;
            case 32:
                await OrbCmd.Channel<DarkOrb>(context, player);
                if (up && player.PlayerCombatState is not null)
                    foreach (var orb in player.PlayerCombatState.OrbQueue.Orbs.OfType<DarkOrb>().ToList())
                        await orb.TriggerPassive(context, null);
                return;
            case 38:
                await ExhaustHand(context, play, up ? 5 : 3);
                if (!self.IsDead) await CardPileCmd.Draw(context, up ? 5 : 3, player);
                return;
            case 39:
                var discard = PileType.Discard.GetPile(player);
                if (discard.IsEmpty) return;
                var recalled = up
                    ? (await CardSelectCmd.FromCombatPile(context, discard, player,
                        new CardSelectorPrefs(Prompt("POTION_SOAK_RECALL"), 1))).FirstOrDefault()
                    : discard.Cards[player.RunState.Rng.CombatCardGeneration.NextInt(discard.Cards.Count)];
                if (recalled is not null) await CardPileCmd.Add(recalled, PileType.Hand);
                return;
            case 40:
                var draw = PileType.Draw.GetPile(player);
                int arrangeCount = Math.Min(up ? 2 : 1, draw.Cards.Count);
                if (arrangeCount == 0) return;
                var arranged = (await CardSelectCmd.FromCombatPile(context, draw, player,
                    new CardSelectorPrefs(Prompt("POTION_SOAK_TOPDECK"), arrangeCount))).ToList();
                foreach (var card in arranged.AsEnumerable().Reverse())
                    draw.MoveToTopInternal(card);
                return;
            case 41:
                var discounted = (await CardSelectCmd.FromHand(context, player,
                    new CardSelectorPrefs(Prompt("POTION_SOAK_DISCOUNT"), 1),
                    c => !c.EnergyCost.CostsX && c.EnergyCost.GetWithModifiers(CostModifiers.All) > 0, play.Card)).FirstOrDefault();
                if (discounted is not null)
                {
                    if (up) discounted.SetToFreeThisTurn();
                    else discounted.EnergyCost.AddThisTurnOrUntilPlayed(-1);
                    discounted.InvokeEnergyCostChanged();
                }
                return;
            case 15:
                int protection = up ? 50 : 30;
                int current = self.GetPower<SoakProtectionPower>()?.Amount ?? 0;
                if (protection > current)
                    await PowerCmd.Apply<SoakProtectionPower>(context, self, protection - current, self, null);
                return;
            case 52:
                var type = new[] { CardType.Attack, CardType.Skill, CardType.Power }[player.RunState.Rng.CombatCardGeneration.NextInt(3)];
                var cards = CardFactory.GetDistinctForCombat(player,
                    player.Character.CardPool.GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint).Where(c => c.Type == type),
                    1, player.RunState.Rng.CombatCardGeneration);
                foreach (var card in cards)
                {
                    if (up) card.SetToFreeThisTurn();
                    await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
                }
                return;
            case 65:
                var enemy = EnemyTarget(play, randomOnly: !up);
                if (enemy is not null)
                {
                    await PowerCmd.Apply<WeakPower>(context, enemy, 1, self, null);
                    await PowerCmd.Apply<VulnerablePower>(context, enemy, 1, self, null);
                }
                return;
            case 42:
                await PlayerCmd.GainEnergy(up ? 2 : 1, player);
                if (!self.IsDead) await CardPileCmd.Draw(context, up ? 3 : 2, player);
                return;
            case 53:
                await AddSongCard(context, player, up);
                return;
            case 54:
                await AddEuphoriaCards(context, player, up ? 2 : 1);
                return;
            case 27:
                await PowerCmd.Apply<FlexPotionPower>(context, self, up ? 2 : 1, self, null);
                await PowerCmd.Apply<SpeedPotionPower>(context, self, up ? 2 : 1, self, null);
                return;
            case 44:
                await DiscardThenDraw(context, player, up ? 2 : 1, play.Card);
                return;
            case 17:
                await PowerCmd.Apply<SlipperyPower>(context, self, 1, self, null);
                await PowerCmd.Apply<SoakTemporarySlipperyPower>(context, self, 1, self, null);
                if (!up) await PowerCmd.Apply<SoakTemporaryDexterityLossPower>(context, self, 1, self, null);
                return;
            case 55:
            case 56:
            case 57:
            case 58:
                await AddRandomTypedCard(context, player, definition.Id, up);
                return;
            case 45:
                await CardPileCmd.Draw(context, 1, player);
                if (up && !self.IsDead)
                    await PowerCmd.Apply<EnergyNextTurnPower>(context, self, 1, self, null);
                return;
            case 59:
                if (up) await PowerCmd.Apply<SoakDuplicatorPlusPower>(context, self, 1, self, null);
                else await PowerCmd.Apply<SoakDuplicatorPower>(context, self, 1, self, null);
                return;
            case 18:
                if (up) await PowerCmd.Apply<SoakFairyGuardPlusPower>(context, self, 1, self, null);
                else await PowerCmd.Apply<SoakFairyGuardPower>(context, self, 1, self, null);
                return;
            case 60:
                if (up) await PowerCmd.Apply<SoakSoldiersStewPlusPower>(context, self, 1, self, null);
                else await PowerCmd.Apply<SoakSoldiersStewPower>(context, self, 1, self, null);
                return;
        }
        await UseNative(definition, context, play, NativeValues(definition.Id, up));
    }

    public static IReadOnlyList<KeyValuePair<string, decimal>> NativeValues(int id, bool up) => id switch
    {
        1 => V("Damage", up ? 6 : 4), 8 => V("Block", up ? 6 : 4), 2 => V("Damage", up ? 10 : 7),
        19 => V("StrengthPower", up ? 3 : 2), 28 => V("Energy", up ? 1 : 0),
        22 => V("DexterityPower", up ? 3 : 2), 61 => V("WeakPower", 1), 62 => V("VulnerablePower", 1),
        9 => V("HealPercent", up ? 8 : 5), 3 => V("PoisonPower", up ? 4 : 3), 29 => V("Stars", 1),
        4 => V("DoomPower", up ? 18 : 12), 23 => V("FocusPower", up ? 1 : 0),
        12 => V("PlatingPower", up ? 4 : 3), 35 => V("Repeat", 1), 5 => V("Demise", up ? 5 : 3),
        13 => V("RegenPower", up ? 3 : 2), 48 => V("Forge", up ? 8 : 5), 49 => V("Summon", up ? 8 : 5),
        31 => V("Repeat", up ? 1 : 0), 63 => V("Repeat", up ? 2 : 1),
        64 => V("StrengthPower", up ? 4 : 3), 14 => V("Block", up ? 6 : 4), 37 => V("Cards", up ? 3 : 2),
        6 => V("Damage", up ? 6 : 4), 7 => V("Damage", up ? 8 : 5), 25 => V("AimPower", up ? 11 : 7),
        43 => V("Cards", up ? 3 : 2), 16 => V("MaxHp", up ? 2 : 1),
        _ => []
    };

    private static KeyValuePair<string, decimal>[] V(string key, decimal value) => [new(key, value)];
    private static MegaCrit.Sts2.Core.Localization.LocString Prompt(string key) => new("rest_site_ui", key);

    public static int DuplicationCost(CardModel card) => card.EnergyCost.CostsX
        ? 0 : Math.Max(0, card.EnergyCost.GetWithModifiers(CostModifiers.All));

    public static Creature? EnemyTarget(CardPlay play, bool randomOnly = false)
    {
        var enemies = play.Player.Creature.CombatState?.HittableEnemies;
        if (enemies is null || enemies.Count == 0) return null;
        return !randomOnly && play.Target is { IsHittable: true } original && enemies.Contains(original)
            ? original : enemies[play.Player.RunState.Rng.CombatTargets.NextInt(enemies.Count)];
    }

    public static async Task UseNative(SoakDefinition definition, PlayerChoiceContext context,
        CardPlay play, IReadOnlyList<KeyValuePair<string, decimal>>? values = null)
    {
        var potion = definition.Potion.ToMutable();
        potion.Owner = play.Player;
        if (values is not null)
            foreach (var value in values) potion.DynamicVars[value.Key].BaseValue = value.Value;
        Creature? target = play.Player.Creature;
        if (potion.TargetType == TargetType.AnyEnemy)
        {
            target = EnemyTarget(play);
            if (target is null) return;
        }
        else if (potion.TargetType == TargetType.AllEnemies || potion.TargetType == TargetType.None) target = null;
        if (!UseMethods.TryGetValue(potion.GetType(), out var method))
            UseMethods[potion.GetType()] = method = AccessTools.Method(potion.GetType(), "OnUse")
                ?? throw new MissingMethodException(potion.GetType().FullName, "OnUse");
        // A card effect must not consume another potion or trigger potion-use relics.
        context.PushModel(potion);
        try
        {
            var task = (Task?)method.Invoke(potion, [context, target]);
            if (task is not null) await task;
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
        finally { context.PopModel(potion); }
    }

    private static async Task AddSongCard(PlayerChoiceContext context, Player player, bool free)
    {
        var tags = new[] { CardTag.Wah, CardTag.Cho, CardTag.Ki };
        var pool = player.UnlockState.CharacterCardPools
            .SelectMany(pool => pool.GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint))
            .Where(card => card.Tags.Any(tags.Contains));
        var generated = CardFactory.GetDistinctForCombat(player, pool, 1, player.RunState.Rng.CombatCardGeneration);
        foreach (var card in generated)
        {
            if (free) card.SetToFreeThisTurn();
            await CardPileCmd.AddGeneratedCardToCombat(card, PileType.Hand, player);
        }
    }

    private static async Task AddRandomTypedCard(PlayerChoiceContext context, Player player, int definitionId, bool choose)
    {
        var characterPool = player.Character.CardPool.GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint);
        IEnumerable<CardModel> pool = definitionId switch
        {
            55 => characterPool.Where(card => card.Type == CardType.Attack),
            56 => characterPool.Where(card => card.Type == CardType.Skill),
            57 => characterPool.Where(card => card.Type == CardType.Power),
            _ => ModelDb.CardPool<ColorlessCardPool>().GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint)
        };
        var generated = CardFactory.GetDistinctForCombat(player, pool, choose ? 2 : 1, player.RunState.Rng.CombatCardGeneration).ToList();
        if (generated.Count == 0) return;
        CardModel? selected = generated[0];
        if (choose)
            selected = await CardSelectCmd.FromChooseACardScreen(context, generated, player, canSkip: false);
        if (selected is not null)
            await CardPileCmd.AddGeneratedCardToCombat(selected, PileType.Hand, player);
    }

    private static async Task AddEuphoriaCards(PlayerChoiceContext context, Player player, int joyCount)
    {
        var state = player.Creature.CombatState;
        if (state is null) return;
        var generated = new List<CardModel>();
        for (int i = 0; i < joyCount; i++) generated.Add(state.CreateCard<Joy>(player));
        for (int i = 0; i < 2; i++) generated.Add(state.CreateCard<Sadness>(player));
        await CardPileCmd.AddGeneratedCardsToCombat(generated, PileType.Hand, player);
    }

    private static async Task DiscardThenDraw(PlayerChoiceContext context, Player player, int requested, CardModel source)
    {
        int count = Math.Min(requested, PileType.Hand.GetPile(player).Cards.Count);
        if (count == 0) return;
        var discarded = (await CardSelectCmd.FromHandForDiscard(context, player,
            new CardSelectorPrefs(Prompt("POTION_SOAK_DISCARD"), count), null, source)).ToList();
        await CardCmd.DiscardAndDraw(context, discarded, discarded.Count);
    }

    private static async Task ExhaustHand(PlayerChoiceContext context, CardPlay play, int requested)
    {
        int count = Math.Min(requested, PileType.Hand.GetPile(play.Player).Cards.Count);
        if (count == 0) return;
        var selected = (await CardSelectCmd.FromHand(context, play.Player,
            new CardSelectorPrefs(CardSelectorPrefs.ExhaustSelectionPrompt, count), null, play.Card)).ToList();
        foreach (var card in selected) await CardCmd.Exhaust(context, card);
    }
}
