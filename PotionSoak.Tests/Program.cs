using System.Reflection;
using System.Runtime.Loader;
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.TestSupport;
using PotionSoak;

string gameDirectory = args.FirstOrDefault() ?? @"D:\SteamLibrary\steamapps\common\Slay the Spire 2";
AssemblyLoadContext.Default.Resolving += (_, name) => {
    string file = Path.Combine(gameDirectory, "data_sts2_windows_x86_64", name.Name + ".dll");
    return File.Exists(file) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(file) : null;
};
int checks = 0;
TestMode.IsOn = true;
var all = SoakCatalog.All;
Check(all.Count == 67 && all.Select(d => d.Id).SequenceEqual(Enumerable.Range(1, 67)),
    "67 unique effects with continuous ids 1-67");
var types = all.Select(d => d.PotionType).Concat(all.Select(d => d.EnchantmentType))
    .Concat(new[] { typeof(StrikeIronclad), typeof(DefendIronclad), typeof(Sharp), typeof(Cascade), typeof(MegaCrit.Sts2.Core.Models.Enchantments.Inky), typeof(MegaCrit.Sts2.Core.Models.Powers.FocusPower), typeof(MegaCrit.Sts2.Core.Models.Powers.LoopPower), typeof(MegaCrit.Sts2.Core.Models.Powers.SlipperyPower), typeof(MegaCrit.Sts2.Core.Models.Powers.DexterityPower), typeof(MegaCrit.Sts2.Core.Models.Powers.DrawCardsNextTurnPower), typeof(MegaCrit.Sts2.Core.Models.Powers.BufferPower), typeof(MegaCrit.Sts2.Core.Models.Powers.DuplicationPower), typeof(MegaCrit.Sts2.Core.Models.Powers.SwordSagePower) })
    .Concat(new[] { typeof(PotionCauldronRelic), typeof(DeprecatedRelicPool), typeof(MegaCrit.Sts2.Core.Models.Relics.DeprecatedRelic), typeof(MegaCrit.Sts2.Core.Models.Powers.ArtifactPower), typeof(MegaCrit.Sts2.Core.Models.Relics.MysticLighter) })
    .Concat(typeof(ModEntry).Assembly.GetTypes().Where(t => !t.IsAbstract && typeof(PowerModel).IsAssignableFrom(t))).ToArray();
ModelDb.Init(types);
Check(all.All(d => ((SoakedEnchantment)d.Enchantment).Definition.Id == d.Id),
    "each enchantment's internal id follows the catalog");
Check(all.All(d => d.Enchantment.Id.Entry.StartsWith("SOAKED_")),
    "each enchantment keeps its SOAKED_ model-id entry regardless of internal numbering");
// Initialize only saved-property metadata in this managed-only harness. The public
// cache initializer logs through Godot OS and requires a native engine process.
var cache = typeof(MegaCrit.Sts2.Core.Multiplayer.Serialization.ModelIdSerializationCache);
var cacheProperties = cache.GetMethod("CachePropertiesForType", BindingFlags.Static | BindingFlags.NonPublic)!;
foreach (var type in types) cacheProperties.Invoke(null, [type, null, null]);
cache.GetField("_initialized", BindingFlags.Static | BindingFlags.NonPublic)!.SetValue(null, true);
// Native screen integration depends on these fields when switching potions.
var nativeEnchantScreen = typeof(MegaCrit.Sts2.Core.Nodes.Screens.CardSelection.NDeckEnchantSelectScreen);
Check(nativeEnchantScreen.GetField("_enchantment", BindingFlags.Instance | BindingFlags.NonPublic)?.FieldType == typeof(EnchantmentModel),
    "native enchant screen supports switching the preview enchantment");
Check(nativeEnchantScreen.GetField("_selectedCards", BindingFlags.Instance | BindingFlags.NonPublic)?.FieldType == typeof(HashSet<CardModel>),
    "native enchant screen exposes its selected preview card");
foreach (var definition in all)
foreach (bool upgraded in new[] { false, true })
{
    var original = ModelDb.Card<StrikeIronclad>().ToMutable();
    if (upgraded) original.UpgradeInternal();
    var preview = (CardModel)original.MutableClone();
    var enchantment = (SoakedEnchantment)definition.Enchantment.ToMutable();
    preview.EnchantInternal(enchantment, 1);
    preview.IsEnchantmentPreview = true;
    enchantment.ModifyCard();
    Check(original.Enchantment is null && original.IsUpgraded == upgraded,
        $"preview leaves original card untouched {definition.Id}/{upgraded}");
    Check(enchantment.Card == preview && preview.IsEnchantmentPreview,
        $"preview enchantment binds only to the clone {definition.Id}/{upgraded}");
    Check(enchantment.CurrentEffect == definition.EffectFor(upgraded),
        $"preview uses actual carrier upgrade tier {definition.Id}/{upgraded}");
}
foreach (var definition in all)
{
    Check(definition.Potion.GetType() == definition.PotionType, $"potion model {definition.Id}");
    var card = ModelDb.Card<StrikeIronclad>().ToMutable();
    var enchant = (SoakedEnchantment)definition.Enchantment.ToMutable();
    Check(enchant.CanEnchant(card), $"fresh card accepts soak {definition.Id}");
    Check(!enchant.ShouldGlowGold, $"soak itself does not cause gold glow {definition.Id}");
    card.EnchantInternal(enchant, 1);
    Check(!card.ShouldGlowGold, $"soaked playable strike does not glow gold {definition.Id}");
    Check(!definition.Enchantment.CanEnchant(card), $"repeat soaking rejected {definition.Id}");
    Check(!ModelDb.Enchantment<Sharp>().CanEnchant(card), $"enchant after soak rejected {definition.Id}");
    var restored = CardModel.FromSerializable(card.ToSerializable());
    Check(restored.Enchantment?.GetType() == definition.EnchantmentType, $"save round trip {definition.Id}");
    Check(restored.Enchantment?.Card == restored, $"save owner binding {definition.Id}");
    var cloned = (CardModel)card.MutableClone();
    Check(cloned.Enchantment?.GetType() == definition.EnchantmentType && cloned.Enchantment.Card == cloned,
        $"combat clone {definition.Id}");
    var method = definition.PotionType.GetMethod("OnUse", BindingFlags.Instance | BindingFlags.NonPublic);
    Check(method is not null && typeof(Task).IsAssignableFrom(method.ReturnType), $"native effect entry {definition.Id}");
    Check(!enchant.Used && !((SoakedEnchantment)cloned.Enchantment!).Used, $"new combat unused {definition.Id}");
    Check(enchant.Status == EnchantmentStatus.Normal, $"new soak icon ready {definition.Id}");
    var player = (Player)RuntimeHelpers.GetUninitializedObject(typeof(Player));
    var creature = new Creature(player, 10, 10);
    typeof(Player).GetField("<Creature>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(player, creature);
    var play = new CardPlay
    {
        Card = card, Player = player, Target = null, ResultPile = PileType.Discard, Resources = default,
        IsAutoPlay = false, PlayIndex = 0, PlayCount = 1
    };
    // No combat state: Apply safely returns; this isolates the trigger gate from engine commands.
    await enchant.OnPlay(new BlockingPlayerChoiceContext(), play);
    Check(enchant.Used, $"first play marks used {definition.Id}");
    Check(enchant.Status == EnchantmentStatus.Disabled, $"first play grays potion icon {definition.Id}");
    Check(!((SoakedEnchantment)cloned.Enchantment!).Used,
        $"unused clone keeps its own trigger {definition.Id}");
    await enchant.OnPlay(new BlockingPlayerChoiceContext(), play);
    Check(enchant.Used, $"repeated play remains used {definition.Id}");
    var expectedTrigger = definition.Id == 26 ? "每回合首次打出时" : "你第一次打出时";
    Check(enchant.TriggerText == expectedTrigger, $"trigger wording {definition.Id}");
    if (definition.Id == 26)
        Check(enchant.TriggerText + "，" + definition.Effect == "每回合首次打出时，在下个回合开始时获得1点力量。",
            "Mazaleth base wording uses the concise delayed-strength sentence");
    Check(enchant.Localization.Any(entry => entry.Item1 == "extraCardText" &&
        entry.Item2 == expectedTrigger + "，{SoakEffect}"), $"localized trigger prefix {definition.Id}");
    if (definition.Id == 26)
    {
        var ownerField = typeof(CardModel).GetField("_owner", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var previousOwner = ownerField.GetValue(card);
        ownerField.SetValue(card, player);
        var otherPlayer = (Player)RuntimeHelpers.GetUninitializedObject(typeof(Player));
        await enchant.AfterPlayerTurnStartEarly(new BlockingPlayerChoiceContext(), otherPlayer);
        Check(enchant.Used && enchant.Status == EnchantmentStatus.Disabled,
            "Mazaleth gift does not refresh on another player's turn");
        await enchant.AfterPlayerTurnStartEarly(new BlockingPlayerChoiceContext(), player);
        Check(!enchant.Used && enchant.Status == EnchantmentStatus.Normal,
            "Mazaleth gift refreshes on its owner's next turn");
        await enchant.OnPlay(new BlockingPlayerChoiceContext(), play);
        Check(enchant.Used && enchant.Status == EnchantmentStatus.Disabled,
            "Mazaleth gift can trigger again after the turn refresh");
        ownerField.SetValue(card, previousOwner);
    }
    var spentClone = (CardModel)card.MutableClone();
    var spentCloneEnchant = (SoakedEnchantment)spentClone.Enchantment!;
    Check(spentCloneEnchant.Used, $"copy retains spent state {definition.Id}");
    Check(spentCloneEnchant.Status == EnchantmentStatus.Disabled, $"copy retains disabled icon {definition.Id}");
    await spentCloneEnchant.BeforeCombatStart();
    Check(!spentCloneEnchant.Used && spentCloneEnchant.Status == EnchantmentStatus.Normal,
        $"fresh combat resets copied card {definition.Id}");
    Check(enchant.Used, $"resetting a copy leaves original spent {definition.Id}");
    await enchant.BeforeCombatStart();
    Check(!enchant.Used, $"next combat resets used {definition.Id}");
    Check(enchant.Status == EnchantmentStatus.Normal, $"next combat restores icon {definition.Id}");
}
var sharpCard = ModelDb.Card<StrikeIronclad>().ToMutable();
sharpCard.EnchantInternal(ModelDb.Enchantment<Sharp>().ToMutable(), 1);
foreach (var definition in all) Check(!definition.Enchantment.CanEnchant(sharpCard), $"soak after enchant rejected {definition.Id}");
foreach (var definition in all)
    foreach (bool upgraded in new[] { false, true })
        foreach (var (key, value) in SoakEffects.NativeValues(definition.Id, upgraded))
        {
            var potion = definition.Potion.ToMutable();
            potion.DynamicVars[key].BaseValue = value;
            Check(potion.DynamicVars[key].BaseValue == value, $"native parameter {definition.Id}/{upgraded}: {key}");
        }
ModEntry.Initialize();
Check(HarmonyLib.Harmony.GetAllPatchedMethods().Any(m => m.DeclaringType == typeof(MegaCrit.Sts2.Core.Entities.RestSite.RestSiteOption)), "rest option patch target");
foreach (var definition in all)
{
    var original = ModelDb.Card<StrikeIronclad>().ToMutable();
    var soak = (SoakedEnchantment)definition.Enchantment.ToMutable();
    original.EnchantInternal(soak, 1);
    var replacement = ModelDb.Card<DefendIronclad>().ToMutable();
    var resolved = new CardTransformation(original, replacement).GetReplacement(null);
    Check(ReferenceEquals(resolved, replacement), $"transform retains replacement {definition.Id}");
    Check(replacement.Enchantment?.GetType() == definition.EnchantmentType, $"transform inherits potion {definition.Id}");
    Check(replacement.Enchantment?.Card == replacement && !ReferenceEquals(replacement.Enchantment, soak), $"transform binds independent soak {definition.Id}");
    Check(replacement.Enchantment is SoakedEnchantment { Used: false, Status: EnchantmentStatus.Normal }, $"transform preserves unused state {definition.Id}");
    var inherited = replacement.Enchantment;
    original.AfterThisWasTransformedInto(replacement);
    Check(ReferenceEquals(replacement.Enchantment, inherited), $"final transform hook is idempotent {definition.Id}");
    // Simulate a deck-add hook choosing a different final card.
    var final = ModelDb.Card<DefendIronclad>().ToMutable();
    original.AfterThisWasTransformedInto(final);
    Check(final.Enchantment?.GetType() == definition.EnchantmentType && final.Enchantment.Card == final, $"final replacement inherits soak {definition.Id}");
    Check(CardModel.FromSerializable(final.ToSerializable()).Enchantment?.GetType() == definition.EnchantmentType, $"transformed soak persists {definition.Id}");
    await soak.OnPlay(new BlockingPlayerChoiceContext(), Play(original));
    var spent = ModelDb.Card<DefendIronclad>().ToMutable();
    new CardTransformation(original, spent).GetReplacement(null);
    Check(spent.Enchantment is SoakedEnchantment { Used: true, Status: EnchantmentStatus.Disabled }, $"spent transform keeps gray icon and gate {definition.Id}");
    original.AfterThisWasTransformedInto(spent);
    Check(((SoakedEnchantment)spent.Enchantment!).Used && soak.Used, $"final hook does not refresh spent soak {definition.Id}");
    await spent.Enchantment.BeforeCombatStart();
    Check(spent.Enchantment is SoakedEnchantment { Used: false, Status: EnchantmentStatus.Normal }, $"transformed soak resets next combat {definition.Id}");
    // Inheritance must still obey the one-enchantment-slot rule.
    var enchanted = ModelDb.Card<DefendIronclad>().ToMutable();
    enchanted.EnchantInternal(ModelDb.Enchantment<Sharp>().ToMutable(), 1);
    original.AfterThisWasTransformedInto(enchanted);
    Check(enchanted.Enchantment?.GetType() == definition.EnchantmentType && enchanted.Enchantment.Card == enchanted, $"transform keeps only original soak {definition.Id}");
    Check(original.Enchantment == soak && soak.Card == original, $"inheritance does not rebind original {definition.Id}");
}
var plain = ModelDb.Card<StrikeIronclad>().ToMutable();
var plainReplacement = ModelDb.Card<DefendIronclad>().ToMutable();
new CardTransformation(plain, plainReplacement).GetReplacement(null);
plain.AfterThisWasTransformedInto(plainReplacement);
Check(plainReplacement.Enchantment is null, "ordinary transformation remains unenchanted");
// Card upgrades select their tier dynamically; saves and transforms must not freeze it.
foreach (var definition in all)
{
    var card = ModelDb.Card<StrikeIronclad>().ToMutable();
    var enchant = (SoakedEnchantment)definition.Enchantment.ToMutable();
    card.EnchantInternal(enchant, 1);
    Check(enchant.CurrentEffect == definition.Effect, $"base tier {definition.Id}");
    var plainText = enchant.DynamicExtraCardText!;
    Check((string)plainText.Variables["SoakEffect"] == definition.Effect, $"base description {definition.Id}");
    card.UpgradeInternal();
    Check(enchant.CurrentEffect == definition.EffectFor(true), $"upgrade changes tier {definition.Id}");
    Check((string)enchant.DynamicDescription.Variables["SoakEffect"] == definition.EffectFor(true), $"upgraded hover description {definition.Id}");
    var saved = CardModel.FromSerializable(card.ToSerializable());
    Check(saved.IsUpgraded && ((SoakedEnchantment)saved.Enchantment!).CurrentEffect == definition.EffectFor(true), $"upgraded save round trip {definition.Id}");
    await enchant.OnPlay(new BlockingPlayerChoiceContext(), Play(card));
    Check(enchant.Used && (string)enchant.DynamicExtraCardText!.Variables["SoakEffect"] == definition.EffectFor(true), $"spent upgraded description {definition.Id}");
    var replacement = ModelDb.Card<DefendIronclad>().ToMutable();
    enchant.InheritTo(replacement);
    Check(((SoakedEnchantment)replacement.Enchantment!).Used && ((SoakedEnchantment)replacement.Enchantment!).CurrentEffect == definition.Effect, $"transform selects new card tier without refreshing {definition.Id}");
}
var distilledChaos = SoakCatalog.Get(67);
Check(distilledChaos.EffectFor(false) == "打出你抽牌堆顶部的1张牌。" &&
    distilledChaos.EffectFor(true) == "打出你抽牌堆顶部的1张牌。在下个回合开始时，再打出你抽牌堆顶部的1张牌。",
    "distilled chaos upgrade splits one card now and one next turn");
Check(SoakEffects.NativeValues(67, false).Count == 0 && SoakEffects.NativeValues(67, true).Count == 0,
    "distilled chaos uses custom split-turn auto-play");
Check(typeof(SoakDistilledChaosNextTurnPower).GetMethod(nameof(PowerModel.AfterAutoPrePlayPhaseEntered))?.DeclaringType ==
    typeof(SoakDistilledChaosNextTurnPower), "delayed distilled chaos resolves at next turn's auto-pre-play phase");
Check(SoakCatalog.Get(66).EffectFor(true).Contains("一种") && !SoakCatalog.Get(66).EffectFor(true).Contains("两种"), "upgraded chaos triggers one upgraded effect");
Check(new[] { 28, 23, 31 }.All(id => SoakCatalog.Get(id).Effect.Contains("在下个回合开始时") && SoakEffects.NativeValues(id, false).Single().Value == 0), "base gains are delayed, not zero");
Check(SoakCatalog.All.Count(d => d.UpgradedEffect is not null) == 67, "67 upgrade definitions");
Check(SoakEffects.NativeValues(43, false).Single() is { Key: "Cards", Value: 2 } &&
    SoakEffects.NativeValues(43, true).Single() is { Key: "Cards", Value: 3 }, "bottled potential draws 2/3 cards");
Check(SoakEffects.NativeValues(16, false).Single() is { Key: "MaxHp", Value: 1 } &&
    SoakEffects.NativeValues(16, true).Single() is { Key: "MaxHp", Value: 2 }, "fruit juice grants 1/2 max HP");
Check(SoakEffects.DuplicationCost(ModelDb.Card<StrikeIronclad>().ToMutable()) == 1 &&
    SoakEffects.DuplicationCost(ModelDb.Card<Cascade>().ToMutable()) == 0,
    "duplication treats X-cost cards as cost 0 for its next-card gate");
Check(SoakCatalog.Get(53).Effect == "将随机一张“哇”牌、“啾”牌或“叽”牌加入你的手牌。" &&
    SoakCatalog.Get(53).EffectFor(true) == "将随机一张“哇”牌、“啾”牌或“叽”牌加入你的手牌。这张牌在本回合可以免费打出。",
    "bottled song adds one melody card at both tiers and only makes it free when upgraded");
Check(SoakCatalog.Get(17).Effect.Contains("在下个回合开始时，失去1层滑溜并失去1点敏捷") &&
    SoakCatalog.Get(17).EffectFor(true).Contains("在下个回合开始时，失去1层滑溜") &&
    !SoakCatalog.Get(17).EffectFor(true).Contains("敏捷"),
    "ghost loses slippery at next turn start and base also loses 1 dexterity");
string TierMeaning(string? text) => string.Concat((text ?? "").Where(char.IsLetterOrDigit));
var repeatedTiers = all.Where(d => TierMeaning(d.Effect) == TierMeaning(d.UpgradedEffect)).Select(d => d.Name).ToList();
Check(repeatedTiers.Count == 0, $"no repeated base/upgraded soak effect: {string.Join("、", repeatedTiers)}");
Check(SoakCatalog.Get(29).EffectFor(true) == "获得1辉星。在下个回合开始时，获得1辉星。" && SoakEffects.NativeValues(29, true).Single() is { Key: "Stars", Value: 1 }, "upgraded star potion gains one now and one next turn");
Check(ModelDb.Power<SoakClarityPower>().InstanceType == MegaCrit.Sts2.Core.Entities.Powers.PowerInstanceType.Instanced, "independent two-turn draw durations");
Check(ModelDb.Power<SoakRadiancePower>().InstanceType == MegaCrit.Sts2.Core.Entities.Powers.PowerInstanceType.Instanced, "independent two-turn energy durations");
foreach (var power in new[] {
    (ISoakPower)ModelDb.Power<SoakFocusNextTurnPower>().ToMutable(),
    (ISoakPower)ModelDb.Power<SoakCapacityNextTurnPower>().ToMutable(),
    (ISoakPower)ModelDb.Power<SoakTemporarySlipperyPower>().ToMutable(),
    (ISoakPower)ModelDb.Power<SoakTemporaryDexterityLossPower>().ToMutable(),
    (ISoakPower)ModelDb.Power<SoakDistilledChaosNextTurnPower>().ToMutable() })
    Check(power.IconPower is not null && power.Localization.Any(entry => entry.Item1 == "description" && entry.Item2.Contains("{Amount}")) && power is MegaCrit.Sts2.Core.Models.PowerModel { Type: MegaCrit.Sts2.Core.Entities.Powers.PowerType.Buff, StackType: MegaCrit.Sts2.Core.Entities.Powers.PowerStackType.Counter }, "delayed focus/capacity power metadata, icon, and description");
Check(typeof(SoakTemporarySlipperyPower).GetMethod(nameof(PowerModel.AfterPlayerTurnStartEarly))?.DeclaringType == typeof(SoakTemporarySlipperyPower) &&
    typeof(SoakTemporaryDexterityLossPower).GetMethod(nameof(PowerModel.AfterPlayerTurnStartEarly))?.DeclaringType == typeof(SoakTemporaryDexterityLossPower),
    "ghost expiry powers run at the next player turn start");
foreach (var power in new[] {
    (ISoakPower)ModelDb.Power<SoakDuplicatorPower>().ToMutable(),
    (ISoakPower)ModelDb.Power<SoakDuplicatorPlusPower>().ToMutable(),
    (ISoakPower)ModelDb.Power<SoakFairyGuardPower>().ToMutable(),
    (ISoakPower)ModelDb.Power<SoakFairyGuardPlusPower>().ToMutable(),
    (ISoakPower)ModelDb.Power<SoakSoldiersStewPower>().ToMutable(),
    (ISoakPower)ModelDb.Power<SoakSoldiersStewPlusPower>().ToMutable() })
    Check(power.IconPower is not null && power.Localization.All(entry => !string.IsNullOrWhiteSpace(entry.Item2)),
        $"new potion power metadata: {power.GetType().Name}");
var fairyBasePower = (ISoakPower)ModelDb.Power<SoakFairyGuardPower>().ToMutable();
var fairyPlusPower = (ISoakPower)ModelDb.Power<SoakFairyGuardPlusPower>().ToMutable();
Check(fairyBasePower is PowerModel { Type: MegaCrit.Sts2.Core.Entities.Powers.PowerType.Buff, StackType: MegaCrit.Sts2.Core.Entities.Powers.PowerStackType.Counter } &&
    fairyPlusPower is PowerModel { Type: MegaCrit.Sts2.Core.Entities.Powers.PowerType.Buff, StackType: MegaCrit.Sts2.Core.Entities.Powers.PowerStackType.Counter } &&
    fairyBasePower.Localization.Single(entry => entry.Item1 == "description").Item2.Contains("接下来{Amount}次") &&
    fairyBasePower.Localization.Single(entry => entry.Item1 == "description").Item2.Contains("12%的格挡") &&
    fairyPlusPower.Localization.Single(entry => entry.Item1 == "description").Item2.Contains("18%的格挡"),
    "fairy guard stacks charges and reports 12%/18% max HP block");
Check(SoakFairyGuardBase.BlockAmount(50, false) == 6m && SoakFairyGuardBase.BlockAmount(50, true) == 9m &&
    SoakFairyGuardBase.BlockAmount(101, false) == 12m && SoakFairyGuardBase.BlockAmount(101, true) == 18m &&
    SoakFairyGuardBase.BlockAmount(5, false) == 0m,
    "fairy guard block is 12%/18% of max HP, rounding down");
Check(typeof(SoakDuplicatorPowerBase).GetMethod(nameof(PowerModel.ModifyCardPlayCount))?.DeclaringType == typeof(SoakDuplicatorPowerBase) &&
    typeof(SoakFairyGuardPower).GetMethod(nameof(PowerModel.ShouldDie))?.DeclaringType == typeof(SoakFairyGuardPower) &&
    typeof(SoakFairyGuardPlusPower).GetMethod(nameof(PowerModel.AfterPreventingDeath))?.DeclaringType == typeof(SoakFairyGuardPlusPower) &&
    typeof(SoakSoldiersStewPowerBase).GetMethod(nameof(PowerModel.BeforeCardPlayed))?.DeclaringType == typeof(SoakSoldiersStewPowerBase),
    "duplication, fairy guard and stew powers override expected hooks");
Check(HarmonyLib.Harmony.GetAllPatchedMethods().Any(m => m.DeclaringType == typeof(MegaCrit.Sts2.Core.Models.Powers.WeakPower)), "weak multiplier Harmony target");
Check(HarmonyLib.Harmony.GetAllPatchedMethods().Any(m => m.DeclaringType == typeof(MegaCrit.Sts2.Core.Models.Powers.VulnerablePower)), "vulnerable multiplier Harmony target");
// Compare the shipped definitions with the human-edited design, including all blanks.
string designPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../药水效果与浸泡平衡草案.md"));
if (!File.Exists(designPath)) designPath = Path.Combine(Directory.GetCurrentDirectory(), "药水效果与浸泡平衡草案.md");
var designRows = File.ReadLines(designPath).Where(l => System.Text.RegularExpressions.Regex.IsMatch(l, @"^\|\s*\d+\s*\|"))
    .Select(l => l.Split('|')[1..^1].Select(c => c.Trim()).ToArray()).ToList();
Check(designRows.Count == 67 && designRows.All(r => r.Length == 7), "67 canonical design rows");
foreach (var row in designRows)
{
    var definition = all.SingleOrDefault(d => d.Name == row[1]);
    if (row[3].Length == 0) Check(definition is null, $"blank potion remains unsupported: {row[1]}");
    else Check(definition is not null &&
        definition.Effect == row[3].Replace("<br>", "\n") &&
        (definition.UpgradedEffect ?? "") == row[4].Replace("<br>", "\n"),
        $"implementation matches design: {row[1]}");
}
// Exercise real damage methods and expiry hooks in a managed combat state.
var waitPatch = new HarmonyLib.Harmony("PotionSoak.ManagedTests");
waitPatch.Patch(HarmonyLib.AccessTools.Method(typeof(MegaCrit.Sts2.Core.Commands.Cmd), "CustomScaledWait"),
    prefix: new HarmonyLib.HarmonyMethod(typeof(ManagedWait), nameof(ManagedWait.Skip)));
foreach (var type in new[] { typeof(MegaCrit.Sts2.Core.Models.Powers.WeakPower), typeof(MegaCrit.Sts2.Core.Models.Powers.VulnerablePower) }) ModelDb.Inject(type);
var actor = Play(ModelDb.Card<StrikeIronclad>().ToMutable()).Player;
var otherActor = Play(ModelDb.Card<StrikeIronclad>().ToMutable()).Player;
var state = new MegaCrit.Sts2.Core.Combat.CombatState();
actor.Creature.CombatState = state;
((List<Creature>)typeof(MegaCrit.Sts2.Core.Combat.CombatState).GetField("_allies", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(state)!).Add(actor.Creature);
var enemy = new Creature((Player)null!, 100, 100) { CombatState = state };
typeof(Creature).GetField("<Side>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(enemy, MegaCrit.Sts2.Core.Combat.CombatSide.Enemy);
var cardOwnerField = typeof(CardModel).GetField("_owner", BindingFlags.Instance | BindingFlags.NonPublic)!;
var soakedAttack = ModelDb.Card<StrikeIronclad>().ToMutable();
cardOwnerField.SetValue(soakedAttack, actor);
soakedAttack.EnchantInternal(ModelDb.Enchantment<SoakedFirePotion>().ToMutable(), 1);
var enchantedAttack = ModelDb.Card<StrikeIronclad>().ToMutable();
cardOwnerField.SetValue(enchantedAttack, actor);
enchantedAttack.EnchantInternal(ModelDb.Enchantment<Sharp>().ToMutable(), 1);
var plainAttack = ModelDb.Card<StrikeIronclad>().ToMutable();
cardOwnerField.SetValue(plainAttack, actor);
var mysticLighter = ModelDb.Relic<MegaCrit.Sts2.Core.Models.Relics.MysticLighter>().ToMutable();
mysticLighter.Owner = actor;
Check(HarmonyLib.Harmony.GetAllPatchedMethods().Any(m => m.DeclaringType == typeof(MegaCrit.Sts2.Core.Models.Relics.MysticLighter)), "MysticLighter compatibility Harmony target");
Check(mysticLighter.ModifyDamageAdditive(enemy, 10, MegaCrit.Sts2.Core.ValueProps.ValueProp.Move, actor.Creature, soakedAttack, null) == 0m,
    "MysticLighter does not reward soak-only cards");
Check(mysticLighter.ModifyDamageAdditive(enemy, 10, MegaCrit.Sts2.Core.ValueProps.ValueProp.Move, actor.Creature, enchantedAttack, null) == 9m,
    "MysticLighter still rewards actual enchantments");
Check(mysticLighter.ModifyDamageAdditive(enemy, 10, MegaCrit.Sts2.Core.ValueProps.ValueProp.Move, actor.Creature, plainAttack, null) == 0m,
    "MysticLighter does not reward plain cards");
var protectionPower = ModelDb.Power<SoakProtectionPower>().ToMutable();
protectionPower.ApplyInternal(actor.Creature, 30);
Check(protectionPower.ModifyDamageMultiplicative(actor.Creature, 10, MegaCrit.Sts2.Core.ValueProps.ValueProp.Move, enemy, null, null) == 0.7m, "lucky protects against enemy attacks");
Check(protectionPower.ModifyDamageMultiplicative(actor.Creature, 10, MegaCrit.Sts2.Core.ValueProps.ValueProp.Unpowered, enemy, null, null) == 0.7m, "lucky protects against enemy unpowered damage");
Check(protectionPower.ModifyDamageMultiplicative(actor.Creature, 10, MegaCrit.Sts2.Core.ValueProps.ValueProp.Move, actor.Creature, null, null) == 1m, "lucky does not reduce self damage");
protectionPower.SetAmount(50);
Check(protectionPower.ModifyDamageMultiplicative(actor.Creature, 10, MegaCrit.Sts2.Core.ValueProps.ValueProp.Move, enemy, null, null) == 0.5m, "upgraded lucky halves enemy damage");
await protectionPower.AfterPlayerTurnStartEarly(new BlockingPlayerChoiceContext(), actor);
Check(actor.Creature.HasPower<SoakProtectionPower>(), "lucky applied mid-turn does not immediately expire");
actor.Creature.BeforeTurnStart(MegaCrit.Sts2.Core.Combat.CombatSide.Player);
await protectionPower.AfterPlayerTurnStartEarly(new BlockingPlayerChoiceContext(), otherActor);
Check(actor.Creature.HasPower<SoakProtectionPower>(), "another player's turn does not expire lucky");
await protectionPower.AfterSideTurnEnd(new BlockingPlayerChoiceContext(), MegaCrit.Sts2.Core.Combat.CombatSide.Player, new[] { actor.Creature });
Check(actor.Creature.HasPower<SoakProtectionPower>(), "lucky survives player's end turn");
await protectionPower.AfterPlayerTurnStartEarly(new BlockingPlayerChoiceContext(), actor);
Check(!actor.Creature.HasPower<SoakProtectionPower>(), "lucky expires at owner's next turn");
var weaknessPower = ModelDb.Power<SoakWeaknessPower>().ToMutable();
weaknessPower.ApplyInternal(actor.Creature, 1);
var weak = ModelDb.Power<MegaCrit.Sts2.Core.Models.Powers.WeakPower>().ToMutable();
weak.ApplyInternal(enemy, 1);
Check(weak.ModifyDamageMultiplicative(null, 10, MegaCrit.Sts2.Core.ValueProps.ValueProp.Move, enemy, null, null) == 0.6m, "upgraded weak replaces 0.75 with 0.6, not a second multiplier");
Check(weak.ModifyDamageMultiplicative(null, 10, MegaCrit.Sts2.Core.ValueProps.ValueProp.Unpowered, enemy, null, null) == 1m, "upgraded weak only modifies attack damage");
weak.DynamicVars["DamageDecrease"].BaseValue = 0.5m;
Check(weak.ModifyDamageMultiplicative(null, 10, MegaCrit.Sts2.Core.ValueProps.ValueProp.Move, enemy, null, null) == 0.5m, "stronger native weak multiplier retained");
weak.DynamicVars["DamageDecrease"].BaseValue = 0.75m;
actor.Creature.BeforeTurnStart(MegaCrit.Sts2.Core.Combat.CombatSide.Player);
await weaknessPower.AfterPlayerTurnStartEarly(new BlockingPlayerChoiceContext(), actor);
Check(!actor.Creature.HasPower<SoakWeaknessPower>() && weak.ModifyDamageMultiplicative(null, 10, MegaCrit.Sts2.Core.ValueProps.ValueProp.Move, enemy, null, null) == 0.75m, "weak returns to native multiplier after expiry");
var vulnerabilityPower = ModelDb.Power<SoakVulnerabilityPower>().ToMutable();
vulnerabilityPower.ApplyInternal(actor.Creature, 1);
var vulnerable = ModelDb.Power<MegaCrit.Sts2.Core.Models.Powers.VulnerablePower>().ToMutable();
vulnerable.ApplyInternal(enemy, 1);
Check(vulnerable.ModifyDamageMultiplicative(enemy, 10, MegaCrit.Sts2.Core.ValueProps.ValueProp.Move, null, null, null) == 1.75m, "upgraded vulnerable replaces 1.5 with 1.75");
vulnerable.DynamicVars["DamageIncrease"].BaseValue = 2m;
Check(vulnerable.ModifyDamageMultiplicative(enemy, 10, MegaCrit.Sts2.Core.ValueProps.ValueProp.Move, null, null, null) == 2m, "stronger native vulnerability retained");
vulnerable.DynamicVars["DamageIncrease"].BaseValue = 1.5m;
await vulnerabilityPower.AfterSideTurnEnd(new BlockingPlayerChoiceContext(), MegaCrit.Sts2.Core.Combat.CombatSide.Player, new[] { actor.Creature });
Check(!actor.Creature.HasPower<SoakVulnerabilityPower>() && vulnerable.ModifyDamageMultiplicative(enemy, 10, MegaCrit.Sts2.Core.ValueProps.ValueProp.Move, null, null, null) == 1.5m, "vulnerable returns to native at player's end turn");
var clarityOne = ModelDb.Power<SoakClarityPower>().ToMutable();
var clarityTwo = ModelDb.Power<SoakClarityPower>().ToMutable();
clarityOne.ApplyInternal(actor.Creature, 2);
clarityTwo.ApplyInternal(actor.Creature, 2);
Check(clarityTwo.ModifyHandDraw(actor, clarityOne.ModifyHandDraw(actor, 5)) == 7, "two clarity sources each add one draw");
Check(clarityOne.ModifyHandDraw(otherActor, 5) == 5, "clarity leaves other players' draws unchanged");
// Cauldron budget, tier thresholds, boss scaling and bundled art are deterministic.
Check(CauldronRules.BaseCapacity == 4 && Enumerable.Range(0, 6).All(i => CauldronRules.CapacityForAct(i) == 4 + i),
    "cauldron capacity starts at four and gains one per act");
foreach (var definition in all)
{
    int expected = definition.Potion.Rarity switch
    {
        MegaCrit.Sts2.Core.Entities.Potions.PotionRarity.Common => 2,
        MegaCrit.Sts2.Core.Entities.Potions.PotionRarity.Uncommon => 3,
        MegaCrit.Sts2.Core.Entities.Potions.PotionRarity.Rare => 4,
        MegaCrit.Sts2.Core.Entities.Potions.PotionRarity.Event => 3,
        _ => 2
    };
    Check(CauldronRules.Potency(definition.Potion) == expected, $"potion potency by rarity {definition.Id}");
}
Check(CauldronRules.Potency(MegaCrit.Sts2.Core.Entities.Potions.PotionRarity.Event) == 3 &&
    CauldronRules.Potency(MegaCrit.Sts2.Core.Entities.Potions.PotionRarity.Token) == 2,
    "event potions cost 3 potency and tokens stay at 2");
Check(new[] { 0, 5, 6, 11, 12, 17, 18, 100 }.Select(CauldronRules.TierFor).SequenceEqual(new[] { 0, 0, 1, 1, 2, 2, 3, 3 }),
    "non-stacking tier thresholds at 6, 12 and 18");
Check(CauldronRules.BossArtifact(0) == 0 && CauldronRules.BossArtifact(1) == 1 && CauldronRules.BossArtifact(2) == 2 &&
    CauldronRules.BossArtifact(3) == 3 && CauldronRules.BossArtifact(99) == 3, "boss artifact follows capped tier");
Check(CauldronRules.BossHealthPercent(0) == 0 && CauldronRules.BossHealthPercent(1) == 5 &&
    CauldronRules.BossHealthPercent(2) == 10 && CauldronRules.BossHealthPercent(3) == 15, "boss health bonus is 5/10/15 percent");
Check(CauldronRules.BossMaxHp(100, 1) == 105m && CauldronRules.BossMaxHp(1000, 3) == 1150m &&
    CauldronRules.BossMaxHp(101, 1) == 107m, "boss max HP uses ceiling of single percentage bonus");
string[] trialDescriptions =
{
    "",
    "Boss生命值额外+5%，初始获得一层人工制品；你初始获得一层虚弱",
    "Boss生命值额外+10%，初始获得两层人工制品；你初始获得一层脆弱",
    "Boss生命值额外+15%，初始获得三层人工制品；你初始获得一层易伤"
};
Check(Enumerable.Range(0, 4).All(tier => CauldronRules.TrialDescription(tier) == trialDescriptions[tier]),
    "relic description shows only the active trial stage");
Check(Enumerable.Range(6, 6).All(potency => CauldronRules.TrialDescription(CauldronRules.TierFor(potency)) == trialDescriptions[1]) &&
    Enumerable.Range(12, 6).All(potency => CauldronRules.TrialDescription(CauldronRules.TierFor(potency)) == trialDescriptions[2]) &&
    CauldronRules.TrialDescription(CauldronRules.TierFor(18)) == trialDescriptions[3],
    "trial descriptions follow potency tier 6-11, 12-17 and 18+");
Check(CauldronRules.TrialDescription(99) == trialDescriptions[3] && CauldronRules.TrialDescription(-1) == "",
    "trial description clamps out-of-range tiers");
Check(CauldronRules.NextTierAfter(5, 2) == 1 && CauldronRules.NextTierAfter(6, 2) == 0 &&
    CauldronRules.NextTierAfter(11, 2) == 2 && CauldronRules.NextTierAfter(12, 3) == 0 &&
    CauldronRules.NextTierAfter(17, 2) == 3 && CauldronRules.NextTierAfter(18, 4) == 0,
    "next soak reports only a newly crossed trial tier");
Check(CauldronRules.NextTrialWarning(5, 2) == "再浸泡将进入第1档试炼：" + trialDescriptions[1] &&
    CauldronRules.NextTrialWarning(11, 2) == "再浸泡将进入第2档试炼：" + trialDescriptions[2] &&
    CauldronRules.NextTrialWarning(17, 2) == "再浸泡将进入第3档试炼：" + trialDescriptions[3] &&
    CauldronRules.NextTrialWarning(4, 1) == "" && CauldronRules.NextTrialWarning(18, 4) == "",
    "warning names the incoming tier and its boss/player modifiers");
Check(Compatibility.Inspect(_ => true).Count == 0,
    "startup compatibility contracts exist in this game build");
var missingResources = Compatibility.Inspect(_ => false);
Check(missingResources.Count == Compatibility.PickerResources.Length &&
    Compatibility.PickerResources.All(path => missingResources.Any(issue =>
        issue.Feature == "picker-resource:" + path && issue.Fallback.Length > 0)),
    "every missing picker resource produces an explicit fallback issue");
var oneMissingResource = Compatibility.Inspect(path => path != Compatibility.BoldFontPath);
Check(oneMissingResource.Count == 1 &&
    oneMissingResource[0].Feature == "picker-resource:" + Compatibility.BoldFontPath,
    "compatibility inspection reports only the missing picker resource");

// Soak picker bar geometry across 720p, 1080p, 16:10 (incl. Steam Deck), ultrawide and 4:3.
foreach (var (pixelW, pixelH) in new[] { (1280, 720), (1920, 1080), (1920, 1200), (1280, 800), (2560, 1080), (1024, 768) })
{
    var vp = SoakBarLayout.LogicalForWindow(pixelW, pixelH);
    Check(vp.Width >= 1919.9f && vp.Height >= 1079.9f, $"expand stretch keeps logical size at least 1920x1080 for {pixelW}x{pixelH}");
    foreach (int potionCount in new[] { 1, 3, 5, 8, 12 })
    {
        var m = SoakBarLayout.Compute(vp.Width, vp.Height, potionCount);
        float barLeft = (vp.Width - m.BarWidth) * 0.5f;
        Check(m.BarWidth > 0f && barLeft >= 0f && barLeft + m.BarWidth <= vp.Width,
            $"soak bar fits horizontally for {pixelW}x{pixelH} potions={potionCount}");
        Check(m.ScrollWidth + m.InfoMinWidth + m.FinishWidth + 2f * m.RowGap + 2f * m.MarginX <= m.BarWidth + 0.01f &&
            m.ScrollWidth >= 62f && m.ScrollHeight >= 60f,
            $"bar columns never overflow width or crush belt scroll for {pixelW}x{pixelH} potions={potionCount}");
        foreach (float hudBottom in new[] { 140f, 170f, 195f })
        {
            float barTop = SoakBarLayout.BarTop(hudBottom);
            float barBottom = barTop + m.BarHeight;
            float cardTop = SoakBarLayout.CardViewportTop(barTop, m);
            float cardBottom = SoakBarLayout.CardViewportBottom(vp.Height, m);
            Check(Math.Abs(cardTop - (barBottom + m.BarToCards)) < 0.01f &&
                barBottom < vp.Height - SoakBarLayout.NativeSideButtonsTop &&
                barBottom < vp.Height * 0.5f - 64f &&
                cardBottom <= vp.Height - SoakBarLayout.NativeBottomTextTop &&
                cardBottom - cardTop >= 600f,
                $"no HUD/bottom-label/side-button overlap for {pixelW}x{pixelH} hud={hudBottom} potions={potionCount}");
        }
    }
}
Check(SoakBarLayout.LogicalForWindow(1280, 720).Height == 1080f &&
    Math.Abs(SoakBarLayout.LogicalForWindow(1280, 800).Height - 1200f) < 0.01f &&
    Math.Abs(SoakBarLayout.LogicalForWindow(2560, 1080).Width - 2560f) < 0.01f,
    "canvas_items expand gives 1080 height at 16:9, 1200 at 16:10 Deck and 2560 width on ultrawide");

foreach (var lang in new[] { "zhs", "zht", "eng", "jpn" })
{
    var entries = SoakUiText.EntriesFor(lang);
    Check(SoakUiText.RequiredKeys.All(k => entries.ContainsKey(k) && !string.IsNullOrWhiteSpace(entries[k])) &&
        entries.Count == SoakUiText.RequiredKeys.Length,
        $"soak bar localization complete for {lang}");
    Check(entries[SoakUiText.BudgetKey].Contains("{spent}") && entries[SoakUiText.BudgetKey].Contains("{capacity}") &&
        entries[SoakUiText.BudgetKey].Contains("{completed}") &&
        entries[SoakUiText.NoPotencyKey].Contains("{cost}") && entries[SoakUiText.NoPotencyKey].Contains("{remaining}") &&
        entries[SoakUiText.PotencyKey].Contains("{cost}") && entries[SoakUiText.PotencyLineKey].Contains("{cost}"),
        $"soak bar placeholders intact for {lang}");
    Check(entries[SoakUiText.FinishWarnKey] != entries[SoakUiText.FinishSafeKey] &&
        entries[SoakUiText.FinishTipKey].Contains("{") == false,
        $"finish warning vs safe-to-end hint distinct for {lang}");
}
Check(!SoakUiText.EntriesFor("eng").Values.Any(v =>
    System.Text.RegularExpressions.Regex.IsMatch(v, "[\\u4e00-\\u9fff]")) &&
    SoakUiText.EntriesFor("eng")[SoakUiText.FinishKey] != SoakUiText.EntriesFor("zhs")[SoakUiText.FinishKey] &&
    SoakUiText.EntriesFor("eng")[SoakUiText.PickCardKey] != SoakUiText.EntriesFor("zhs")[SoakUiText.PickCardKey],
    "English bar strings contain no hardcoded Chinese characters");
Check(!SoakRestSiteOption.RestActionConsumed(0) && SoakRestSiteOption.RestActionConsumed(1) &&
    SoakRestSiteOption.RestActionConsumed(3) && SoakRestSiteOption.RestActionConsumed(-1) == false,
    "rest action consumed iff at least one card has been soaked (matches finish hint rule)");
Check(typeof(CauldronTrialPower).GetInterfaces().Contains(typeof(ISoakPower)) &&
    ModelDb.Relic<PotionCauldronRelic>().Rarity == MegaCrit.Sts2.Core.Entities.Relics.RelicRarity.Starter,
    "relic is starter-only and boss marker is registered for localization");
Check(typeof(PotionCauldronRelic).GetProperty(nameof(PotionCauldronRelic.TotalPotency))?.GetCustomAttribute<MegaCrit.Sts2.Core.Saves.Runs.SavedPropertyAttribute>() is not null,
    "cauldron potency is saved");
var starterPatch = typeof(PotionCauldronRelic).Assembly.GetType("PotionSoak.CauldronStarterRelicPatch")
    ?.GetMethod("Postfix", BindingFlags.Static | BindingFlags.NonPublic);
Check(starterPatch is not null && starterPatch.GetParameters().Select(p => p.Name).SequenceEqual(new[] { "__instance", "silent" }),
    "starter relic postfix can skip silent multiplayer snapshots");
var cauldron = ModelDb.Relic<PotionCauldronRelic>();
Check(cauldron.Id.Entry == "POTION_CAULDRON_RELIC", "cauldron localization key uses the uppercase native model id");
Check(PotionCauldronRelic.TitleForLanguage("zhs") == "药水锅" &&
    PotionCauldronRelic.TitleForLanguage("zht") == "药水锅" &&
    PotionCauldronRelic.TitleForLanguage("eng") == "Potion Cauldron", "cauldron title follows the game language");
Check(PotionCauldronRelic.DescriptionTemplate.Contains("每一次到休息处时，药力补充至上限。") &&
    !PotionCauldronRelic.DescriptionTemplate.Contains("当前累计药力") &&
    !PotionCauldronRelic.DescriptionTemplate.Contains("累计 6") &&
    PotionCauldronRelic.DescriptionTemplate.Contains("{trial}") &&
    !PotionCauldronRelic.DescriptionTemplate.Contains("Boss"), "cauldron description reserves the dynamic trial line");
Check(ModelDb.RelicPool<DeprecatedRelicPool>().AllRelicIds.Contains(cauldron.Id),
    "cauldron belongs to a non-dropping native pool so RelicModel.Pool can resolve");
var unlockPatch = typeof(PotionCauldronRelic).Assembly.GetType("PotionSoak.CauldronRelicUnlockedForInspectPatch")
    ?.GetMethod("Postfix", BindingFlags.Static | BindingFlags.NonPublic);
object?[] unlockArgs = { Enumerable.Empty<RelicModel>() };
unlockPatch?.Invoke(null, unlockArgs);
Check(unlockArgs[0] is IEnumerable<RelicModel> unlocked && unlocked.Contains(ModelDb.Relic<PotionCauldronRelic>()),
    "cauldron inspect exposure includes our relic without changing native unlock pools");
Check(HarmonyLib.Harmony.GetAllPatchedMethods().Any(m => m.DeclaringType == typeof(MegaCrit.Sts2.Core.Unlocks.UnlockState) && m.Name == "get_Relics"),
    "relic inspector unlock visibility patch is applied");
Check(typeof(ModEntry).Assembly.GetManifestResourceNames().Contains("PotionSoak.Assets.potion_cauldron.png"),
    "potion cauldron art is embedded in the mod DLL under its English resource name");
waitPatch.UnpatchAll("PotionSoak.ManagedTests");
Console.WriteLine($"PASS: {checks} checks. 67 potion models, no soak glow, mutual exclusion, serialization, copying, first-play gray status, transformation inheritance, base/upgraded tiers, design parity, delayed stacking, cauldron budget/scaling, embedded art, parameter keys and Harmony targets.");

CardPlay Play(CardModel card)
{
    var player = (Player)RuntimeHelpers.GetUninitializedObject(typeof(Player));
    var creature = new Creature(player, 10, 10);
    typeof(Player).GetField("<Creature>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(player, creature);
    return new CardPlay
    {
        Card = card, Player = player, Target = null, ResultPile = PileType.Discard, Resources = default,
        IsAutoPlay = false, PlayIndex = 0, PlayCount = 1
    };
}

void Check(bool condition, string name) { checks++; if (!condition) throw new Exception("FAIL: " + name); }


static class ManagedWait
{
    public static bool Skip(ref Task __result) { __result = Task.CompletedTask; return false; }
}
