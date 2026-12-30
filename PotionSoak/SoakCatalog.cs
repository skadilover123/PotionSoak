using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace PotionSoak;

public sealed record SoakDefinition(int Id, Type PotionType, Type EnchantmentType, string Name, string Effect, string? UpgradedEffect, Func<PotionModel> GetPotion, Func<EnchantmentModel> GetEnchantment)
{
    public PotionModel Potion => GetPotion();
    public EnchantmentModel Enchantment => GetEnchantment();
    public string EffectFor(bool upgraded) => upgraded && !string.IsNullOrWhiteSpace(UpgradedEffect) ? UpgradedEffect : Effect;
}

public static class SoakCatalog
{
    // IDs 1–43 are save-compatible with v0.1.5.
    public static readonly IReadOnlyList<SoakDefinition> All = new SoakDefinition[]
    {
        new(1, typeof(ExplosiveAmpoule), typeof(SoakedExplosiveAmpoule), "爆炸安瓿", "对所有敌人造成4点伤害。", "对所有敌人造成6点伤害。", ModelDb.Potion<ExplosiveAmpoule>, ModelDb.Enchantment<SoakedExplosiveAmpoule>),
        new(2, typeof(BlockPotion), typeof(SoakedBlockPotion), "格挡药水", "获得4点格挡。", "获得6点格挡。", ModelDb.Potion<BlockPotion>, ModelDb.Enchantment<SoakedBlockPotion>),
        new(3, typeof(FirePotion), typeof(SoakedFirePotion), "火焰药水", "造成7点伤害。", "造成10点伤害。", ModelDb.Potion<FirePotion>, ModelDb.Enchantment<SoakedFirePotion>),
        new(4, typeof(FlexPotion), typeof(SoakedFlexPotion), "肌肉药水", "获得2点力量，回合结束时失去2点力量。", "获得3点力量，回合结束时失去3点力量。", ModelDb.Potion<FlexPotion>, ModelDb.Enchantment<SoakedFlexPotion>),
        new(5, typeof(StrengthPotion), typeof(SoakedStrengthPotion), "力量药水", "在下个回合开始时，获得1点力量。", "获得1点力量。", ModelDb.Potion<StrengthPotion>, ModelDb.Enchantment<SoakedStrengthPotion>),
        new(6, typeof(DexterityPotion), typeof(SoakedDexterityPotion), "敏捷药水", "在下个回合开始时，获得1点敏捷。", "获得1点敏捷。", ModelDb.Potion<DexterityPotion>, ModelDb.Enchantment<SoakedDexterityPotion>),
        new(7, typeof(EnergyPotion), typeof(SoakedEnergyPotion), "能量药水", "在下个回合开始时，获得1点能量。", "获得1点能量。", ModelDb.Potion<EnergyPotion>, ModelDb.Enchantment<SoakedEnergyPotion>),
        new(8, typeof(SpeedPotion), typeof(SoakedSpeedPotion), "速度药水", "获得2点敏捷，回合结束时失去2点敏捷。", "获得3点敏捷，回合结束时失去3点敏捷。", ModelDb.Potion<SpeedPotion>, ModelDb.Enchantment<SoakedSpeedPotion>),
        new(9, typeof(WeakPotion), typeof(SoakedWeakPotion), "虚弱药水", "给予1层虚弱。", "给予1层虚弱。在你的下个回合开始前，有虚弱状态的敌人造成的攻击伤害降低40%。", ModelDb.Potion<WeakPotion>, ModelDb.Enchantment<SoakedWeakPotion>),
        new(10, typeof(SwiftPotion), typeof(SoakedSwiftPotion), "迅捷药水", "抽1张牌。", "抽1张牌，那张牌在本回合获得保留。", ModelDb.Potion<SwiftPotion>, ModelDb.Enchantment<SoakedSwiftPotion>),
        new(11, typeof(VulnerablePotion), typeof(SoakedVulnerablePotion), "易伤药水", "给予1层易伤。", "给予1层易伤。本回合有易伤状态的敌人受到的攻击伤害增加75%。", ModelDb.Potion<VulnerablePotion>, ModelDb.Enchantment<SoakedVulnerablePotion>),
        new(12, typeof(BloodPotion), typeof(SoakedBloodPotion), "鲜血药水", "回复你最大生命值的5%。", "回复你最大生命值的8%。", ModelDb.Potion<BloodPotion>, ModelDb.Enchantment<SoakedBloodPotion>),
        new(13, typeof(PoisonPotion), typeof(SoakedPoisonPotion), "毒药水", "给予3层中毒。", "给予4层中毒。", ModelDb.Potion<PoisonPotion>, ModelDb.Enchantment<SoakedPoisonPotion>),
        new(14, typeof(StarPotion), typeof(SoakedStarPotion), "星星药水", "获得1辉星。", "获得1辉星。在下个回合开始时，获得1辉星。", ModelDb.Potion<StarPotion>, ModelDb.Enchantment<SoakedStarPotion>),
        new(15, typeof(PotionOfDoom), typeof(SoakedPotionOfDoom), "灾厄药水", "给予12层灾厄。", "给予18层灾厄。", ModelDb.Potion<PotionOfDoom>, ModelDb.Enchantment<SoakedPotionOfDoom>),
        new(16, typeof(FocusPotion), typeof(SoakedFocusPotion), "集中药水", "在下个回合开始时，获得1集中。", "获得1集中。", ModelDb.Potion<FocusPotion>, ModelDb.Enchantment<SoakedFocusPotion>),
        new(17, typeof(Fortifier), typeof(SoakedFortifier), "固化药水", "将你的格挡变为1.5倍（向下取整）。", "将你的格挡变为2倍。", ModelDb.Potion<Fortifier>, ModelDb.Enchantment<SoakedFortifier>),
        new(18, typeof(LiquidBronze), typeof(SoakedLiquidBronze), "流动铜液", "获得1点荆棘。", "获得1点荆棘。在本回合获得2点荆棘。", ModelDb.Potion<LiquidBronze>, ModelDb.Enchantment<SoakedLiquidBronze>),
        new(19, typeof(Clarity), typeof(SoakedClarity), "明晰提取物", "在下个回合多抽1张牌。", "在下两个回合多抽1张牌。", ModelDb.Potion<Clarity>, ModelDb.Enchantment<SoakedClarity>),
        new(20, typeof(RadiantTincture), typeof(SoakedRadiantTincture), "明耀酊剂", "在下个回合获得1能量。", "在下2个回合开始时，获得1能量。", ModelDb.Potion<RadiantTincture>, ModelDb.Enchantment<SoakedRadiantTincture>),
        new(21, typeof(BlessingOfTheForge), typeof(SoakedBlessingOfTheForge), "熔炉的祝福", "升级你手牌中的1张牌。", "升级你手牌中的2张牌。", ModelDb.Potion<BlessingOfTheForge>, ModelDb.Enchantment<SoakedBlessingOfTheForge>),
        new(22, typeof(HeartOfIron), typeof(SoakedHeartOfIron), "铁心药水", "获得3层覆甲。", "获得4层覆甲。", ModelDb.Potion<HeartOfIron>, ModelDb.Enchantment<SoakedHeartOfIron>),
        new(23, typeof(StableSerum), typeof(SoakedStableSerum), "稳定血清", "保留你的2张牌1回合。", "保留你的手牌1回合。", ModelDb.Potion<StableSerum>, ModelDb.Enchantment<SoakedStableSerum>),
        new(24, typeof(PowderedDemise), typeof(SoakedPowderedDemise), "消亡粉末", "敌人在自身每个回合结束时失去3点生命。", "敌人在自身每个回合结束时失去5点生命。", ModelDb.Potion<PowderedDemise>, ModelDb.Enchantment<SoakedPowderedDemise>),
        new(25, typeof(RegenPotion), typeof(SoakedRegenPotion), "再生药水", "获得2层再生。", "获得3层再生。", ModelDb.Potion<RegenPotion>, ModelDb.Enchantment<SoakedRegenPotion>),
        new(26, typeof(Ashwater), typeof(SoakedAshwater), "灰水", "消耗你手牌中的1张牌。", "消耗你手牌中的2张牌。", ModelDb.Potion<Ashwater>, ModelDb.Enchantment<SoakedAshwater>),
        new(27, typeof(CunningPotion), typeof(SoakedCunningPotion), "狡诈药水", "将1张小刀+加入你的手牌。", "将1张墨影小刀+加入你的手牌。", ModelDb.Potion<CunningPotion>, ModelDb.Enchantment<SoakedCunningPotion>),
        new(28, typeof(KingsCourage), typeof(SoakedKingsCourage), "王之勇气", "铸造5。", "铸造8。", ModelDb.Potion<KingsCourage>, ModelDb.Enchantment<SoakedKingsCourage>),
        new(29, typeof(BoneBrew), typeof(SoakedBoneBrew), "骨头酿", "召唤5。", "召唤8。", ModelDb.Potion<BoneBrew>, ModelDb.Enchantment<SoakedBoneBrew>),
        new(30, typeof(PotionOfCapacity), typeof(SoakedPotionOfCapacity), "扩容药水", "在下个回合开始时，获得1个充能球栏位。", "获得1个充能球栏位。", ModelDb.Potion<PotionOfCapacity>, ModelDb.Enchantment<SoakedPotionOfCapacity>),
        new(31, typeof(GigantificationPotion), typeof(SoakedGigantificationPotion), "超巨化药水", "你打出的下一张攻击牌造成1.5倍伤害（向下取整）。", "你打出的下一张攻击牌造成2倍伤害。", ModelDb.Potion<GigantificationPotion>, ModelDb.Enchantment<SoakedGigantificationPotion>),
        new(32, typeof(EntropicBrew), typeof(SoakedEntropicBrew), "混沌药水", "随机触发白名单中一种药水的浸泡效果；排除混沌药水自身。", "随机触发白名单中一种药水的升级浸泡效果；排除混沌药水自身。", ModelDb.Potion<EntropicBrew>, ModelDb.Enchantment<SoakedEntropicBrew>),
        new(33, typeof(BeetleJuice), typeof(SoakedBeetleJuice), "甲虫汁", "目标敌人在下1个回合中造成的攻击伤害减少30%。", "目标敌人在下2个回合中造成的攻击伤害减少30%。", ModelDb.Potion<BeetleJuice>, ModelDb.Enchantment<SoakedBeetleJuice>),
        new(34, typeof(DistilledChaos), typeof(SoakedDistilledChaos), "精炼混沌", "打出你抽牌堆顶部的1张牌。", "打出你抽牌堆顶部的2张牌。", ModelDb.Potion<DistilledChaos>, ModelDb.Enchantment<SoakedDistilledChaos>),
        new(35, typeof(ShacklingPotion), typeof(SoakedShacklingPotion), "镣铐药水", "所有敌人在这个回合失去3点力量。", "所有敌人在这个回合失去4点力量。", ModelDb.Potion<ShacklingPotion>, ModelDb.Enchantment<SoakedShacklingPotion>),
        new(36, typeof(ShipInABottle), typeof(SoakedShipInABottle), "瓶中船", "获得4点格挡，下个回合开始时再获得4点格挡。", "获得6点格挡，下个回合开始时再获得6点格挡。", ModelDb.Potion<ShipInABottle>, ModelDb.Enchantment<SoakedShipInABottle>),
        new(37, typeof(SneckoOil), typeof(SoakedSneckoOil), "异蛇之油", "抽2张牌，在本回合随机化你所有手牌的耗能。", "抽3张牌，在本回合随机化你所有手牌的耗能。", ModelDb.Potion<SneckoOil>, ModelDb.Enchantment<SoakedSneckoOil>),
        new(38, typeof(CosmicConcoction), typeof(SoakedCosmicConcoction), "宇宙药剂", "将1张升级的无色牌加入你的手牌。", "将1张升级的无色牌加入你的手牌。那张牌在本回合可以免费打出。", ModelDb.Potion<CosmicConcoction>, ModelDb.Enchantment<SoakedCosmicConcoction>),
        new(39, typeof(PotOfGhouls), typeof(SoakedPotOfGhouls), "尸鬼瓮", "在下个回合开始时，将1张灵魂加入你的手牌。", "将1张灵魂加入你的手牌。", ModelDb.Potion<PotOfGhouls>, ModelDb.Enchantment<SoakedPotOfGhouls>),
        new(40, typeof(EssenceOfDarkness), typeof(SoakedEssenceOfDarkness), "黑暗精华", "生成1个黑暗充能球。", "生成1个黑暗充能球。触发所有黑暗充能球的被动。", ModelDb.Potion<EssenceOfDarkness>, ModelDb.Enchantment<SoakedEssenceOfDarkness>),
        new(41, typeof(GlowwaterPotion), typeof(SoakedGlowwaterPotion), "发光水", "消耗你的3张手牌，然后抽3张牌（手牌不足时消耗全部）。", "消耗你的5张手牌，然后抽5张牌（手牌不足时消耗全部）。", ModelDb.Potion<GlowwaterPotion>, ModelDb.Enchantment<SoakedGlowwaterPotion>),
        new(42, typeof(FoulPotion), typeof(SoakedFoulPotion), "污浊药水", "对所有玩家和敌人造成4点伤害。", "对所有玩家和敌人造成6点伤害。", ModelDb.Potion<FoulPotion>, ModelDb.Enchantment<SoakedFoulPotion>),
        new(43, typeof(PotionShapedRock), typeof(SoakedPotionShapedRock), "药水形状的石头", "造成5点伤害。", "造成8点伤害。", ModelDb.Potion<PotionShapedRock>, ModelDb.Enchantment<SoakedPotionShapedRock>),
        new(44, typeof(LiquidMemories), typeof(SoakedLiquidMemories), "液态记忆", "将弃牌堆中的1张随机牌加入手牌，不改变其耗能。", "选择弃牌堆中的1张牌加入手牌，不改变其耗能。", ModelDb.Potion<LiquidMemories>, ModelDb.Enchantment<SoakedLiquidMemories>),
        new(45, typeof(DropletOfPrecognition), typeof(SoakedDropletOfPrecognition), "预知之滴", "选择抽牌堆中的1张牌置于抽牌堆顶。", "选择抽牌堆中的2张牌置于抽牌堆顶。", ModelDb.Potion<DropletOfPrecognition>, ModelDb.Enchantment<SoakedDropletOfPrecognition>),
        new(46, typeof(TouchOfInsanity), typeof(SoakedTouchOfInsanity), "癫狂之触", "选择1张手牌，使其本回合耗能减少1（最低为0，不影响X费牌）。", "选择1张手牌，使其本回合可以免费打出（最低为0，不影响X费牌）。", ModelDb.Potion<TouchOfInsanity>, ModelDb.Enchantment<SoakedTouchOfInsanity>),
        new(47, typeof(PrecisionPotion), typeof(SoakedPrecisionPotion), "精密药水", "获得7点瞄准。", "获得11点瞄准。", ModelDb.Potion<PrecisionPotion>, ModelDb.Enchantment<SoakedPrecisionPotion>),
        new(48, typeof(LuckyTonic), typeof(SoakedLuckyTonic), "幸运补剂", "在你的下个回合开始前，受到敌人的伤害减少30%。", "在你的下个回合开始前，受到敌人的伤害减半。", ModelDb.Potion<LuckyTonic>, ModelDb.Enchantment<SoakedLuckyTonic>),
        new(49, typeof(MazalethsGift), typeof(SoakedMazalethsGift), "马萨雷斯的赠礼", "下个回合开始时获得1点力量。", "获得1点力量。", ModelDb.Potion<MazalethsGift>, ModelDb.Enchantment<SoakedMazalethsGift>),
        new(50, typeof(OrobicAcid), typeof(SoakedOrobicAcid), "欧洛巴斯之酸", "往你的手牌中加入一张随机攻击牌、一张随机技能牌或一张随机能力牌。", "往你的手牌中加入一张随机攻击牌、一张随机技能牌或一张随机能力牌。这张牌在本回合免费。", ModelDb.Potion<OrobicAcid>, ModelDb.Enchantment<SoakedOrobicAcid>),
        new(51, typeof(PotionOfBinding), typeof(SoakedPotionOfBinding), "缚魂药水", "给予随机敌人1层虚弱和1层易伤。", "给予一名敌人1层虚弱和1层易伤（沿用卡牌目标，无有效敌方目标时随机选择）。", ModelDb.Potion<PotionOfBinding>, ModelDb.Enchantment<SoakedPotionOfBinding>),
    };

    public static SoakDefinition? Find(PotionModel potion) => All.FirstOrDefault(d => d.PotionType == potion.GetType());
    public static SoakDefinition Get(int id) => All.Single(d => d.Id == id);
}

public sealed class SoakedExplosiveAmpoule : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(1); }
public sealed class SoakedBlockPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(2); }
public sealed class SoakedFirePotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(3); }
public sealed class SoakedFlexPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(4); }
public sealed class SoakedStrengthPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(5); }
public sealed class SoakedDexterityPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(6); }
public sealed class SoakedEnergyPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(7); }
public sealed class SoakedSpeedPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(8); }
public sealed class SoakedWeakPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(9); }
public sealed class SoakedSwiftPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(10); }
public sealed class SoakedVulnerablePotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(11); }
public sealed class SoakedBloodPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(12); }
public sealed class SoakedPoisonPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(13); }
public sealed class SoakedStarPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(14); }
public sealed class SoakedPotionOfDoom : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(15); }
public sealed class SoakedFocusPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(16); }
public sealed class SoakedFortifier : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(17); }
public sealed class SoakedLiquidBronze : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(18); }
public sealed class SoakedClarity : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(19); }
public sealed class SoakedRadiantTincture : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(20); }
public sealed class SoakedBlessingOfTheForge : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(21); }
public sealed class SoakedHeartOfIron : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(22); }
public sealed class SoakedStableSerum : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(23); }
public sealed class SoakedPowderedDemise : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(24); }
public sealed class SoakedRegenPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(25); }
public sealed class SoakedAshwater : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(26); }
public sealed class SoakedCunningPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(27); }
public sealed class SoakedKingsCourage : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(28); }
public sealed class SoakedBoneBrew : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(29); }
public sealed class SoakedPotionOfCapacity : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(30); }
public sealed class SoakedGigantificationPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(31); }
public sealed class SoakedEntropicBrew : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(32); }
public sealed class SoakedBeetleJuice : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(33); }
public sealed class SoakedDistilledChaos : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(34); }
public sealed class SoakedShacklingPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(35); }
public sealed class SoakedShipInABottle : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(36); }
public sealed class SoakedSneckoOil : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(37); }
public sealed class SoakedCosmicConcoction : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(38); }
public sealed class SoakedPotOfGhouls : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(39); }
public sealed class SoakedEssenceOfDarkness : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(40); }
public sealed class SoakedGlowwaterPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(41); }
public sealed class SoakedFoulPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(42); }
public sealed class SoakedPotionShapedRock : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(43); }
public sealed class SoakedLiquidMemories : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(44); }
public sealed class SoakedDropletOfPrecognition : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(45); }
public sealed class SoakedTouchOfInsanity : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(46); }
public sealed class SoakedPrecisionPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(47); }
public sealed class SoakedLuckyTonic : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(48); }
public sealed class SoakedMazalethsGift : SoakedEnchantment
{
    public override SoakDefinition Definition => SoakCatalog.Get(49);
    public override string TriggerText => "每回合首次打出时";

    // Only this potion refreshes on its owner's next turn; all other soaks
    // remain spent until the next combat.
    public override Task AfterPlayerTurnStartEarly(PlayerChoiceContext choiceContext, Player player)
    {
        if (HasCard && Card.Owner == player) ResetUsed();
        return Task.CompletedTask;
    }
}
public sealed class SoakedOrobicAcid : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(50); }
public sealed class SoakedPotionOfBinding : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(51); }
