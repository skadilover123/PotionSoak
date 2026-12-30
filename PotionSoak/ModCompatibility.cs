using System.Reflection;
using Godot;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.TestSupport;

namespace PotionSoak;

public sealed record CompatibilityIssue(string Feature, string Problem, string Fallback);

/// <summary>
/// Game updates can rename private fields or remove native UI resources. Check
/// those contracts at startup and let the affected feature degrade explicitly.
/// </summary>
public static class Compatibility
{
    private const string LogPrefix = "[PotionSoak]";
    private static readonly HashSet<string> Reported = [];

    public const string PickerFallback = "退回原版附魔选择界面，仅能使用第一瓶本次可负担的药水";
    public const string ExperimentFallback = "实验体仅保留首个形态的试炼，后续形态不再增加试炼与人工制品";
    public const string ArtFallback = "保留文本效果，图标使用原版或空占位";

    public const string BoldFontPath = "res://themes/fonts/zhs/source_han_serif_sc_bold_shared.tres";
    public const string BodyFontPath = "res://themes/fonts/zhs/source_han_serif_sc_medium_shared.tres";
    public const string SlabPath = "res://images/atlases/ui_atlas.sprites/settings_tab_selected.tres";
    public const string SlotPath = "res://images/atlases/ui_atlas.sprites/event_button.tres";
    public const string RingPath = "res://images/atlases/ui_atlas.sprites/event_button_outline.tres";

    public static readonly string[] PickerResources =
    [
        BoldFontPath, BodyFontPath, SlabPath, SlotPath, RingPath
    ];

    public static FieldInfo? FindField(Type owner, string name, Type expected)
    {
        for (var type = owner; type is not null && type != typeof(object); type = type.BaseType)
        {
            var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (field is not null) return field.FieldType == expected ? field : null;
        }
        return null;
    }

    private static CompatibilityIssue MissingPickerResource(string path) =>
        new("picker-resource:" + path, $"缺少界面资源 {path}", PickerFallback);

    public static List<CompatibilityIssue> Inspect(Func<string, bool>? resourceExists = null)
    {
        var issues = new List<CompatibilityIssue>();
        if (FindField(typeof(NDeckEnchantSelectScreen), "_enchantment", typeof(EnchantmentModel)) is null)
            issues.Add(new("picker-enchantment-field",
                "NDeckEnchantSelectScreen._enchantment 缺失或类型改变", PickerFallback));
        if (FindField(typeof(NDeckEnchantSelectScreen), "_selectedCards", typeof(HashSet<CardModel>)) is null)
            issues.Add(new("picker-selection-field",
                "NDeckEnchantSelectScreen._selectedCards 缺失或类型改变", PickerFallback));
        if (FindField(typeof(TestSubject), "_respawns", typeof(int)) is null)
            issues.Add(new("trial-experiment-field",
                "TestSubject._respawns 缺失或类型改变", ExperimentFallback));
        if (resourceExists is not null)
            foreach (var path in PickerResources.Where(path => !resourceExists(path)))
                issues.Add(MissingPickerResource(path));
        return issues;
    }

    public static void WarnOnce(string feature, string problem, string fallback)
    {
        if (!Reported.Add(feature)) return;
        GD.PushWarning($"{LogPrefix} 兼容性提示 [{feature}] {problem}；已降级：{fallback}");
    }

    public static void Report(IEnumerable<CompatibilityIssue> issues)
    {
        foreach (var issue in issues)
            WarnOnce(issue.Feature, issue.Problem, issue.Fallback);
    }

    public static void ReportMissingPickerResource(string path) =>
        Report([MissingPickerResource(path)]);

    public static void CheckAtStartup()
    {
        // The managed test harness has no Godot engine behind ResourceLoader.
        if (TestMode.IsOn) return;
        try
        {
            Report(Inspect(path => ResourceLoader.Exists(path)));
        }
        catch (Exception ex)
        {
            WarnOnce("startup-check", $"兼容性自检异常：{ex.GetType().Name}: {ex.Message}",
                "跳过预检；相关功能在首次使用时继续检查并降级");
        }
    }
}
