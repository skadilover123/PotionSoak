using MegaCrit.Sts2.Core.Localization;

namespace PotionSoak;

/// <summary>
/// Localized chrome strings for the soak picker bar. Potion names come from native
/// potion LocStrings; custom soak trigger/effect bodies come from SoakCatalog.
/// </summary>
public static class SoakUiText
{
    public const string TitleKey = "POTION_SOAK_UI_TITLE";
    public const string BudgetKey = "POTION_SOAK_UI_BUDGET";
    public const string FinishKey = "POTION_SOAK_UI_FINISH";
    public const string FinishWarnKey = "POTION_SOAK_UI_FINISH_WARN";
    public const string FinishSafeKey = "POTION_SOAK_UI_FINISH_SAFE";
    public const string FinishTipKey = "POTION_SOAK_UI_FINISH_TIP";
    public const string NoPotencyKey = "POTION_SOAK_UI_NO_POTENCY";
    public const string PotencyKey = "POTION_SOAK_UI_POTENCY";
    public const string PotencyLineKey = "POTION_SOAK_UI_POTENCY_LINE";
    public const string UnupgradedKey = "POTION_SOAK_UI_UNUPGRADED";
    public const string UpgradedKey = "POTION_SOAK_UI_UPGRADED";
    public const string PickerHintKey = "POTION_SOAK_UI_PICKER_HINT";
    public const string FallbackTipKey = "POTION_SOAK_UI_FALLBACK_TIP";
    public const string PickCardKey = "POTION_SOAK_PICK_CARD";

    public static readonly string[] RequiredKeys =
    [
        TitleKey, BudgetKey, FinishKey, FinishWarnKey, FinishSafeKey, FinishTipKey,
        NoPotencyKey, PotencyKey, PotencyLineKey, UnupgradedKey, UpgradedKey,
        PickerHintKey, FallbackTipKey, PickCardKey
    ];

    public static Dictionary<string, string> EntriesFor(string? language)
    {
        if (language is "zhs")
        {
            return new Dictionary<string, string>
            {
                [TitleKey] = "药水浸泡",
                [BudgetKey] = "药力已用 {spent}/{capacity} · 已浸泡 {completed}",
                [FinishKey] = "结束浸泡",
                [FinishWarnKey] = "结束将消耗本次休息行动",
                [FinishSafeKey] = "未浸泡卡牌，结束不耗行动",
                [FinishTipKey] = "结束本次浸泡并返回休息处。\n浸泡过至少 1 张牌后结束，会消耗本次休息行动；尚未浸泡则不消耗。",
                [NoPotencyKey] = "药力不足（需 {cost} / 剩 {remaining}）",
                [PotencyKey] = "药力 {cost}",
                [PotencyLineKey] = "药力消耗：{cost}",
                [UnupgradedKey] = "未升级",
                [UpgradedKey] = "已升级",
                [PickerHintKey] = "选择药水 · 悬停卡牌查看档位效果 · 点击卡牌预览浸泡",
                [FallbackTipKey] = "兼容模式：使用第一瓶本次可负担的药水，取消可退出",
                [PickCardKey] = "选择1张可浸泡的牌"
            };
        }
        if (language is "zht")
        {
            return new Dictionary<string, string>
            {
                [TitleKey] = "藥水浸泡",
                [BudgetKey] = "藥力已用 {spent}/{capacity} · 已浸泡 {completed}",
                [FinishKey] = "結束浸泡",
                [FinishWarnKey] = "結束將消耗本次休息行動",
                [FinishSafeKey] = "未浸泡卡牌，結束不耗行動",
                [FinishTipKey] = "結束本次浸泡並返回休息處。\n浸泡過至少 1 張牌後結束，會消耗本次休息行動；尚未浸泡則不消耗。",
                [NoPotencyKey] = "藥力不足（需 {cost} / 剩 {remaining}）",
                [PotencyKey] = "藥力 {cost}",
                [PotencyLineKey] = "藥力消耗：{cost}",
                [UnupgradedKey] = "未升級",
                [UpgradedKey] = "已升級",
                [PickerHintKey] = "選擇藥水 · 懸停卡牌查看檔位效果 · 點擊卡牌預覽浸泡",
                [FallbackTipKey] = "相容模式：使用第一瓶本次可負擔的藥水，取消可退出",
                [PickCardKey] = "選擇1張可浸泡的牌"
            };
        }
        return new Dictionary<string, string>
        {
            [TitleKey] = "Potion Soak",
            [BudgetKey] = "Potency {spent}/{capacity} · Soaked {completed}",
            [FinishKey] = "Finish Soak",
            [FinishWarnKey] = "Consumes this rest action",
            [FinishSafeKey] = "0 soaked · free to end",
            [FinishTipKey] = "Finish soaking and return to the rest site.\nConsumes this rest action only if you have soaked at least 1 card.",
            [NoPotencyKey] = "Low potency: need {cost}, {remaining} left",
            [PotencyKey] = "Potency {cost}",
            [PotencyLineKey] = "Potency cost: {cost}",
            [UnupgradedKey] = "Unupgraded",
            [UpgradedKey] = "Upgraded",
            [PickerHintKey] = "Pick a potion · Hover cards for tier effects · Click to preview soak",
            [FallbackTipKey] = "Compatibility mode: uses the first affordable potion; cancel to leave",
            [PickCardKey] = "Choose 1 card to soak"
        };
    }

    public static void Install()
    {
        LocManager.Instance.GetTable("rest_site_ui")
            .MergeWith(EntriesFor(LocManager.Instance.Language));
    }

    public static string Get(string key) => new LocString("rest_site_ui", key).GetFormattedText();

    public static string Get(string key, params (string Name, int Value)[] vars)
    {
        var text = new LocString("rest_site_ui", key);
        foreach (var (name, value) in vars) text.Add(name, value);
        return text.GetFormattedText();
    }

    public static string FinishHintFor(int completed) => completed > 0
        ? Get(FinishWarnKey)
        : Get(FinishSafeKey);
}