using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.Nodes.RestSite;

namespace PotionSoak;

[ModInitializer(nameof(Initialize))]
public static class ModEntry
{
    public static void Initialize()
    {
        // RelicModel.Pool searches the native pools and throws when a custom relic
        // belongs to none of them. Keep the starter out of reward pools, but give
        // it a non-dropping home so tooltip/localization helpers can inspect Pool.
        ModHelper.AddModelToPool<DeprecatedRelicPool, PotionCauldronRelic>();
        new Harmony("PotionSoak").PatchAll(typeof(ModEntry).Assembly);
    }
}

[HarmonyPatch(typeof(RestSiteOption), nameof(RestSiteOption.Generate))]
internal static class RestSitePatch
{
    private static void Postfix(Player player, List<RestSiteOption> __result)
    {
        if (!__result.Any(o => o.OptionId == "POTION_SOAK")) __result.Add(new SoakRestSiteOption(player));
    }
}

[HarmonyPatch(typeof(ModelDb), nameof(ModelDb.Init))]
internal static class LocalizationPatch
{
    private static void Postfix()
    {
        SoakText.Install();
        LocManager.Instance.SubscribeToLocaleChange(SoakText.Install);
    }
}

internal static class SoakText
{
    public static void Install()
    {
        var table = LocManager.Instance.GetTable("rest_site_ui");
        var translations = (Dictionary<string, string>)AccessTools.Field(typeof(LocTable), "_translations").GetValue(table)!;
        translations["OPTION_POTION_SOAK.name"] = "浸泡";
        translations["OPTION_POTION_SOAK.description"] = "药水浸泡牌，永久保留效果，按牌面说明的时机触发。本次休息可用{capacity}点药力；普通、罕见、稀有药水分别消耗2、3、4点，可连续浸泡直到药力不足或结束。浸泡占用本次休息处行动。";
        translations["OPTION_POTION_SOAK.descriptionDisabled"] = "需要携带1瓶本次剩余药力足够且可浸泡的药水，以及1张可打出且未附魔、未浸泡的牌。";
        translations["POTION_SOAK_RETAIN"] = "选择{Amount}张手牌，本回合保留";
        translations["POTION_SOAK_RECALL"] = "选择1张弃牌加入手牌，不改变耗能";
        translations["POTION_SOAK_TOPDECK"] = "选择{Amount}张牌置于抽牌堆顶";
        translations["POTION_SOAK_DISCOUNT"] = "选择1张非X费手牌，降低本回合耗能";
        translations["POTION_SOAK_PICK_CARD"] = "选择1张可浸泡的牌";
        foreach (var definition in SoakCatalog.All)
        {
            var loc = LocManager.Instance.GetTable("enchantments");
            var entries = (Dictionary<string, string>)AccessTools.Field(typeof(LocTable), "_translations").GetValue(loc)!;
            foreach (var (key, value) in ((SoakedEnchantment)definition.Enchantment).Localization)
                entries[definition.Enchantment.Id.Entry + "." + key] = value;
        }
        var relicLoc = LocManager.Instance.GetTable("relics");
        var relicEntries = (Dictionary<string, string>)AccessTools.Field(typeof(LocTable), "_translations").GetValue(relicLoc)!;
        var relicEntry = ModelDb.Relic<PotionCauldronRelic>().Id.Entry;
        relicEntries[relicEntry + ".title"] = PotionCauldronRelic.TitleForLanguage(LocManager.Instance.Language);
        relicEntries[relicEntry + ".description"] = PotionCauldronRelic.DescriptionTemplate;
        relicEntries[relicEntry + ".flavor"] = "“别问锅里是什么——先问你的药水还剩几瓶。”";
        var powerLoc = LocManager.Instance.GetTable("powers");
        var powerEntries = (Dictionary<string, string>)AccessTools.Field(typeof(LocTable), "_translations").GetValue(powerLoc)!;
        foreach (var type in typeof(ModEntry).Assembly.GetTypes().Where(t => !t.IsAbstract && typeof(PowerModel).IsAssignableFrom(t) && typeof(ISoakPower).IsAssignableFrom(t)))
        {
            var power = (PowerModel)typeof(ModelDb).GetMethod(nameof(ModelDb.Power))!.MakeGenericMethod(type).Invoke(null, null)!;
            foreach (var (key, value) in ((ISoakPower)power).Localization) powerEntries[power.Id.Entry + "." + key] = value;
        }
    }
}

[HarmonyPatch(typeof(RestSiteOption), "get_IconPath")]
internal static class RestIconPatch
{
    private static void Postfix(RestSiteOption __instance, ref string __result)
    {
        if (__instance is SoakRestSiteOption soak) __result = soak.CustomIconPath;
    }
}

[HarmonyPatch(typeof(RestSiteOption), "get_Icon")]
internal static class SoakRestArtPatch
{
    private static bool Prefix(RestSiteOption __instance, ref Godot.Texture2D __result)
    {
        if (__instance is not SoakRestSiteOption) return true;
        __result = SoakRestArt.Icon;
        return false;
    }
}

[HarmonyPatch(typeof(NRestSiteButton), "Reload")]
internal static class SoakRestButtonPatch
{
    private static void Postfix(RestSiteOption? ____option, Godot.TextureRect? ____icon,
        Godot.Control? ____outline, Godot.ShaderMaterial? ____hsv)
    {
        if (____option is SoakRestSiteOption soak && ____icon is not null &&
            ____outline is not null && ____hsv is not null)
            SoakRestArt.Configure(____icon, ____outline, ____hsv, soak.IsEnabled);
    }
}

// Inherit before deck history and card-entry hooks inspect the replacement.
[HarmonyPatch(typeof(CardTransformation), nameof(CardTransformation.GetReplacement))]
internal static class SoakTransformationPatch
{
    private static void Postfix(CardTransformation __instance, CardModel? __result)
    {
        if (__result is not null && __instance.Original.Enchantment is SoakedEnchantment soak)
            soak.InheritTo(__result);
    }
}

// Deck-add hooks may replace the initially generated card with another model.
// Apply to the final card too, before its transformation callbacks run.
[HarmonyPatch(typeof(CardModel), nameof(CardModel.AfterThisWasTransformedInto))]
internal static class FinalSoakTransformationPatch
{
    private static void Prefix(CardModel __instance, CardModel card)
    {
        if (__instance.Enchantment is SoakedEnchantment soak) soak.InheritTo(card);
    }
}

[HarmonyPatch(typeof(EnchantmentModel), "get_IconPath")]
internal static class SoakIconPatch
{
    private static bool Prefix(EnchantmentModel __instance, ref string __result)
    {
        if (__instance is not SoakedEnchantment soaked) return true;
        // EnchantmentModel.Icon loads CompressedTexture2D, so use the native PNG,
        // rather than the potion belt's AtlasTexture resource.
        __result = soaked.Definition.Potion.LargeImagePath;
        return false;
    }
}

// Evaluate the description from the bound card, including after its first play.
[HarmonyPatch(typeof(EnchantmentModel), "get_DynamicExtraCardText")]
internal static class SoakCardTextPatch
{
    private static bool Prefix(EnchantmentModel __instance, ref LocString? __result)
    {
        if (__instance is not SoakedEnchantment soak) return true;
        __result = new LocString("enchantments", soak.Id.Entry + ".extraCardText");
        __result.Add("SoakEffect", soak.CurrentEffect);
        return false;
    }
}

[HarmonyPatch(typeof(EnchantmentModel), "get_DynamicDescription")]
internal static class SoakDescriptionPatch
{
    private static bool Prefix(EnchantmentModel __instance, ref LocString __result)
    {
        if (__instance is not SoakedEnchantment soak) return true;
        __result = new LocString("enchantments", soak.Id.Entry + ".description");
        __result.Add("SoakEffect", soak.CurrentEffect);
        return false;
    }
}

// Native upgrade comparisons don't bind an upgraded clone to the enchantment.
[HarmonyPatch(typeof(CardModel), nameof(CardModel.GetDescriptionForUpgradePreview))]
internal static class SoakUpgradePreviewPatch
{
    private static void Postfix(CardModel __instance, ref string __result)
    {
        if (__instance.Enchantment is SoakedEnchantment soak && !__instance.IsUpgraded)
            __result = __result.Replace("[purple]" + soak.TriggerText + "，" + soak.Definition.Effect + "[/purple]",
                "[purple]" + soak.TriggerText + "，" + soak.Definition.EffectFor(true) + "[/purple]");
    }
}

[HarmonyPatch(typeof(PowerModel), "get_PackedIconPath")]
internal static class PowerIconPatch
{
    private static void Postfix(PowerModel __instance, ref string __result)
    {
        if (__instance is ISoakPower soak) __result = soak.IconPower.PackedIconPath;
    }
}

[HarmonyPatch(typeof(PowerModel), "get_ResolvedBigIconPath")]
internal static class BigPowerIconPatch
{
    private static bool Prefix(PowerModel __instance, ref string __result)
    {
        if (__instance is not ISoakPower soak) return true;
        __result = soak.IconPower.ResolvedBigIconPath;
        return false;
    }
}

// Soaked cards occupy the native enchantment slot for display and persistence,
// but they are not native enchantments for effects that reward any enchantment.
[HarmonyPatch(typeof(MysticLighter), nameof(MysticLighter.ModifyDamageAdditive))]
internal static class MysticLighterSoakPatch
{
    private static void Postfix(CardModel? cardSource, ref decimal __result)
    {
        if (cardSource?.Enchantment is SoakedEnchantment) __result = 0m;
    }
}
