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
    // IDs are internal lookup keys; saves identify enchantments by model ID.
    public static readonly IReadOnlyList<SoakDefinition> All = new SoakDefinition[]
    {
        new(1, typeof(ExplosiveAmpoule), typeof(SoakedExplosiveAmpoule), "爆炸安瓿", "对所有敌人造成4点伤害。", "对所有敌人造成6点伤害。", ModelDb.Potion<ExplosiveAmpoule>, ModelDb.Enchantment<SoakedExplosiveAmpoule>),
        new(2, typeof(FirePotion), typeof(SoakedFirePotion), "火焰药水", "造成7点伤害。", "造成10点伤害。", ModelDb.Potion<FirePotion>, ModelDb.Enchantment<SoakedFirePotion>),
        new(3, typeof(PoisonPotion), typeof(SoakedPoisonPotion), "毒药水", "给予3层中毒。", "给予4层中毒。", ModelDb.Potion<PoisonPotion>, ModelDb.Enchantment<SoakedPoisonPotion>),
        new(4, typeof(PotionOfDoom), typeof(SoakedPotionOfDoom), "灾厄药水", "给予12层灾厄。", "给予18层灾厄。", ModelDb.Potion<PotionOfDoom>, ModelDb.Enchantment<SoakedPotionOfDoom>),
        new(5, typeof(PowderedDemise), typeof(SoakedPowderedDemise), "消亡粉末", "敌人在自身的每个回合结束时，失去3点生命。", "敌人在自身的每个回合结束时，失去5点生命。", ModelDb.Potion<PowderedDemise>, ModelDb.Enchantment<SoakedPowderedDemise>),
        new(6, typeof(FoulPotion), typeof(SoakedFoulPotion), "污浊药水", "对所有玩家和敌人造成4点伤害。", "对所有玩家和敌人造成6点伤害。", ModelDb.Potion<FoulPotion>, ModelDb.Enchantment<SoakedFoulPotion>),
        new(7, typeof(PotionShapedRock), typeof(SoakedPotionShapedRock), "药水形状的石头", "造成5点伤害。", "造成8点伤害。", ModelDb.Potion<PotionShapedRock>, ModelDb.Enchantment<SoakedPotionShapedRock>),
        new(8, typeof(BlockPotion), typeof(SoakedBlockPotion), "格挡药水", "获得4点格挡。", "获得6点格挡。", ModelDb.Potion<BlockPotion>, ModelDb.Enchantment<SoakedBlockPotion>),
        new(9, typeof(BloodPotion), typeof(SoakedBloodPotion), "鲜血药水", "回复你最大生命值的5%。", "回复你最大生命值的8%。", ModelDb.Potion<BloodPotion>, ModelDb.Enchantment<SoakedBloodPotion>),
        new(10, typeof(Fortifier), typeof(SoakedFortifier), "固化药水", "将你的格挡变为1.5倍（向下取整）。", "将你的格挡变为2倍。", ModelDb.Potion<Fortifier>, ModelDb.Enchantment<SoakedFortifier>),
        new(11, typeof(LiquidBronze), typeof(SoakedLiquidBronze), "流动铜液", "获得1点荆棘。", "获得1点荆棘。在本回合获得2点荆棘。", ModelDb.Potion<LiquidBronze>, ModelDb.Enchantment<SoakedLiquidBronze>),
        new(12, typeof(HeartOfIron), typeof(SoakedHeartOfIron), "铁心药水", "获得3层覆甲。", "获得4层覆甲。", ModelDb.Potion<HeartOfIron>, ModelDb.Enchantment<SoakedHeartOfIron>),
        new(13, typeof(RegenPotion), typeof(SoakedRegenPotion), "再生药水", "获得2层再生。", "获得3层再生。", ModelDb.Potion<RegenPotion>, ModelDb.Enchantment<SoakedRegenPotion>),
        new(14, typeof(ShipInABottle), typeof(SoakedShipInABottle), "瓶中船", "获得4点格挡。在下个回合开始时，获得4点格挡。", "获得6点格挡。在下个回合开始时，获得6点格挡。", ModelDb.Potion<ShipInABottle>, ModelDb.Enchantment<SoakedShipInABottle>),
        new(15, typeof(LuckyTonic), typeof(SoakedLuckyTonic), "幸运补剂", "在你的下个回合开始前，受到敌人的伤害减少30%。", "在你的下个回合开始前，受到敌人的伤害减半。", ModelDb.Potion<LuckyTonic>, ModelDb.Enchantment<SoakedLuckyTonic>),
        new(16, typeof(FruitJuice), typeof(SoakedFruitJuice), "果汁", "获得1点最大生命值。", "获得2点最大生命值。", ModelDb.Potion<FruitJuice>, ModelDb.Enchantment<SoakedFruitJuice>),
        new(17, typeof(GhostInAJar), typeof(SoakedGhostInAJar), "罐装幽灵", "获得1层滑溜。在下个回合开始时，失去1层滑溜并失去1点敏捷。", "获得1层滑溜。在下个回合开始时，失去1层滑溜。", ModelDb.Potion<GhostInAJar>, ModelDb.Enchantment<SoakedGhostInAJar>),
        new(18, typeof(FairyInABottle), typeof(SoakedFairyInABottle), "瓶中精灵", "在你的下个回合开始前，首次受到致命伤害时，将生命值保留在1点，并获得相当于最大生命值12%的格挡。", "在你的下个回合开始前，首次受到致命伤害时，将生命值保留在1点，并获得相当于最大生命值18%的格挡。", ModelDb.Potion<FairyInABottle>, ModelDb.Enchantment<SoakedFairyInABottle>),
        new(19, typeof(FlexPotion), typeof(SoakedFlexPotion), "肌肉药水", "获得2点力量。在你的这个回合结束时，失去2点力量。", "获得3点力量。在你的这个回合结束时，失去3点力量。", ModelDb.Potion<FlexPotion>, ModelDb.Enchantment<SoakedFlexPotion>),
        new(20, typeof(StrengthPotion), typeof(SoakedStrengthPotion), "力量药水", "在下个回合开始时，获得1点力量。", "获得1点力量。", ModelDb.Potion<StrengthPotion>, ModelDb.Enchantment<SoakedStrengthPotion>),
        new(21, typeof(DexterityPotion), typeof(SoakedDexterityPotion), "敏捷药水", "在下个回合开始时，获得1点敏捷。", "获得1点敏捷。", ModelDb.Potion<DexterityPotion>, ModelDb.Enchantment<SoakedDexterityPotion>),
        new(22, typeof(SpeedPotion), typeof(SoakedSpeedPotion), "速度药水", "获得2点敏捷。在你的这个回合结束时，失去2点敏捷。", "获得3点敏捷。在你的这个回合结束时，失去3点敏捷。", ModelDb.Potion<SpeedPotion>, ModelDb.Enchantment<SoakedSpeedPotion>),
        new(23, typeof(FocusPotion), typeof(SoakedFocusPotion), "集中药水", "在下个回合开始时，获得1集中。", "获得1集中。", ModelDb.Potion<FocusPotion>, ModelDb.Enchantment<SoakedFocusPotion>),
        new(24, typeof(GigantificationPotion), typeof(SoakedGigantificationPotion), "超巨化药水", "你打出的下一张攻击牌将会造成1.5倍伤害（向下取整）。", "你打出的下一张攻击牌将会造成2倍伤害。", ModelDb.Potion<GigantificationPotion>, ModelDb.Enchantment<SoakedGigantificationPotion>),
        new(25, typeof(PrecisionPotion), typeof(SoakedPrecisionPotion), "精密药水", "获得7点瞄准。", "获得11点瞄准。", ModelDb.Potion<PrecisionPotion>, ModelDb.Enchantment<SoakedPrecisionPotion>),
        new(26, typeof(MazalethsGift), typeof(SoakedMazalethsGift), "马萨雷斯的赠礼", "在下个回合开始时获得1点力量。", "获得1点力量。", ModelDb.Potion<MazalethsGift>, ModelDb.Enchantment<SoakedMazalethsGift>),
        new(27, typeof(FyshOil), typeof(SoakedFyshOil), "异鱼之油", "获得1点力量和1点敏捷。在你的这个回合结束时，失去1点力量和1点敏捷。", "获得2点力量和2点敏捷。在你的这个回合结束时，失去2点力量和2点敏捷。", ModelDb.Potion<FyshOil>, ModelDb.Enchantment<SoakedFyshOil>),
        new(28, typeof(EnergyPotion), typeof(SoakedEnergyPotion), "能量药水", "在下个回合开始时，获得1点能量。", "获得1点能量。", ModelDb.Potion<EnergyPotion>, ModelDb.Enchantment<SoakedEnergyPotion>),
        new(29, typeof(StarPotion), typeof(SoakedStarPotion), "星星药水", "获得1辉星。", "获得1辉星。在下个回合开始时，获得1辉星。", ModelDb.Potion<StarPotion>, ModelDb.Enchantment<SoakedStarPotion>),
        new(30, typeof(RadiantTincture), typeof(SoakedRadiantTincture), "明耀酊剂", "在你的下个回合开始时，获得1点能量。", "在你的下2个回合开始时，获得1点能量。", ModelDb.Potion<RadiantTincture>, ModelDb.Enchantment<SoakedRadiantTincture>),
        new(31, typeof(PotionOfCapacity), typeof(SoakedPotionOfCapacity), "扩容药水", "在下个回合开始时，获得1个充能球栏位。", "获得1个充能球栏位。", ModelDb.Potion<PotionOfCapacity>, ModelDb.Enchantment<SoakedPotionOfCapacity>),
        new(32, typeof(EssenceOfDarkness), typeof(SoakedEssenceOfDarkness), "黑暗精华", "生成1个黑暗充能球。", "生成1个黑暗充能球。触发所有黑暗充能球的被动。", ModelDb.Potion<EssenceOfDarkness>, ModelDb.Enchantment<SoakedEssenceOfDarkness>),
        new(33, typeof(SwiftPotion), typeof(SoakedSwiftPotion), "迅捷药水", "抽1张牌。", "抽1张牌，那张牌在本回合获得保留。", ModelDb.Potion<SwiftPotion>, ModelDb.Enchantment<SoakedSwiftPotion>),
        new(34, typeof(Clarity), typeof(SoakedClarity), "明晰提取物", "在你的下个回合开始时，额外抽1张牌。", "在你的下2个回合开始时，额外抽1张牌。", ModelDb.Potion<Clarity>, ModelDb.Enchantment<SoakedClarity>),
        new(35, typeof(StableSerum), typeof(SoakedStableSerum), "稳定血清", "选择你手牌中的两张牌，使其在本回合保留。", "保留你的手牌1回合。", ModelDb.Potion<StableSerum>, ModelDb.Enchantment<SoakedStableSerum>),
        new(36, typeof(Ashwater), typeof(SoakedAshwater), "灰水", "消耗你手牌中的一张牌。", "消耗你手牌中的两张牌。", ModelDb.Potion<Ashwater>, ModelDb.Enchantment<SoakedAshwater>),
        new(37, typeof(SneckoOil), typeof(SoakedSneckoOil), "异蛇之油", "抽2张牌。在本回合随机化你手牌中所有牌的耗能。", "抽3张牌。在本回合随机化你手牌中所有牌的耗能。", ModelDb.Potion<SneckoOil>, ModelDb.Enchantment<SoakedSneckoOil>),
        new(38, typeof(GlowwaterPotion), typeof(SoakedGlowwaterPotion), "发光水", "消耗你手牌中的3张牌，然后抽3张牌（手牌不足时消耗全部）。", "消耗你手牌中的5张牌，然后抽5张牌（手牌不足时消耗全部）。", ModelDb.Potion<GlowwaterPotion>, ModelDb.Enchantment<SoakedGlowwaterPotion>),
        new(39, typeof(LiquidMemories), typeof(SoakedLiquidMemories), "液态记忆", "将你弃牌堆中的一张随机牌放入你的手牌，不改变其耗能。", "选择你弃牌堆中的一张牌放入你的手牌，不改变其耗能。", ModelDb.Potion<LiquidMemories>, ModelDb.Enchantment<SoakedLiquidMemories>),
        new(40, typeof(DropletOfPrecognition), typeof(SoakedDropletOfPrecognition), "预知之滴", "选择你抽牌堆中的一张牌，置于你的抽牌堆顶。", "选择你抽牌堆中的两张牌，置于你的抽牌堆顶。", ModelDb.Potion<DropletOfPrecognition>, ModelDb.Enchantment<SoakedDropletOfPrecognition>),
        new(41, typeof(TouchOfInsanity), typeof(SoakedTouchOfInsanity), "癫狂之触", "选择你手牌中的一张牌，使其本回合耗能减少1（最低为0，不影响X费牌）。", "选择你手牌中的一张牌，使其本回合可以免费打出（不影响X费牌）。", ModelDb.Potion<TouchOfInsanity>, ModelDb.Enchantment<SoakedTouchOfInsanity>),
        new(42, typeof(Ambergris), typeof(SoakedAmbergris), "龙涎香", "获得1点能量，抽2张牌。", "获得2点能量，抽3张牌。", ModelDb.Potion<Ambergris>, ModelDb.Enchantment<SoakedAmbergris>),
        new(43, typeof(BottledPotential), typeof(SoakedBottledPotential), "瓶装潜能", "将你的手牌洗入你的抽牌堆。抽2张牌。", "将你的手牌洗入你的抽牌堆。抽3张牌。", ModelDb.Potion<BottledPotential>, ModelDb.Enchantment<SoakedBottledPotential>),
        new(44, typeof(GamblersBrew), typeof(SoakedGamblersBrew), "赌徒特酿", "丢弃一张牌，然后抽1张牌。", "丢弃两张牌，然后抽2张牌。", ModelDb.Potion<GamblersBrew>, ModelDb.Enchantment<SoakedGamblersBrew>),
        new(45, typeof(CureAll), typeof(SoakedCureAll), "痊愈药水", "抽1张牌。", "抽1张牌。在你的下个回合开始时，获得1点能量。", ModelDb.Potion<CureAll>, ModelDb.Enchantment<SoakedCureAll>),
        new(46, typeof(BlessingOfTheForge), typeof(SoakedBlessingOfTheForge), "熔炉的祝福", "升级你手牌中的一张牌。", "升级你手牌中的两张牌。", ModelDb.Potion<BlessingOfTheForge>, ModelDb.Enchantment<SoakedBlessingOfTheForge>),
        new(47, typeof(CunningPotion), typeof(SoakedCunningPotion), "狡诈药水", "将1张小刀+加入你的手牌。", "将1张墨影小刀+加入你的手牌。", ModelDb.Potion<CunningPotion>, ModelDb.Enchantment<SoakedCunningPotion>),
        new(48, typeof(KingsCourage), typeof(SoakedKingsCourage), "王之勇气", "铸造5。", "铸造8。", ModelDb.Potion<KingsCourage>, ModelDb.Enchantment<SoakedKingsCourage>),
        new(49, typeof(BoneBrew), typeof(SoakedBoneBrew), "骨头酿", "召唤5。", "召唤8。", ModelDb.Potion<BoneBrew>, ModelDb.Enchantment<SoakedBoneBrew>),
        new(50, typeof(CosmicConcoction), typeof(SoakedCosmicConcoction), "宇宙药剂", "将1张升级的无色牌加入你的手牌。", "将1张升级的无色牌加入你的手牌。那张牌在本回合可以免费打出。", ModelDb.Potion<CosmicConcoction>, ModelDb.Enchantment<SoakedCosmicConcoction>),
        new(51, typeof(PotOfGhouls), typeof(SoakedPotOfGhouls), "尸鬼瓮", "在下个回合开始时，将1张灵魂加入你的手牌。", "将1张灵魂加入你的手牌。", ModelDb.Potion<PotOfGhouls>, ModelDb.Enchantment<SoakedPotOfGhouls>),
        new(52, typeof(OrobicAcid), typeof(SoakedOrobicAcid), "欧洛巴斯之酸", "往你的手牌中加入一张随机攻击牌、一张随机技能牌或一张随机能力牌。", "往你的手牌中加入一张随机攻击牌、一张随机技能牌或一张随机能力牌。这张牌在本回合免费。", ModelDb.Potion<OrobicAcid>, ModelDb.Enchantment<SoakedOrobicAcid>),
        new(53, typeof(BottledSong), typeof(SoakedBottledSong), "瓶装歌曲", "将随机一张“哇”牌、“啾”牌或“叽”牌加入你的手牌。", "将随机一张“哇”牌、“啾”牌或“叽”牌加入你的手牌。这张牌在本回合可以免费打出。", ModelDb.Potion<BottledSong>, ModelDb.Enchantment<SoakedBottledSong>),
        new(54, typeof(CrystallineEuphoria), typeof(SoakedCrystallineEuphoria), "幸福结晶", "将一张喜悦加入你的手牌。\n将两张悲伤加入你的手牌。", "将两张喜悦加入你的手牌。\n将两张悲伤加入你的手牌。", ModelDb.Potion<CrystallineEuphoria>, ModelDb.Enchantment<SoakedCrystallineEuphoria>),
        new(55, typeof(AttackPotion), typeof(SoakedAttackPotion), "攻击药水", "将随机一张攻击牌加入你的手牌。", "从2张随机攻击牌中选择1张加入你的手牌。", ModelDb.Potion<AttackPotion>, ModelDb.Enchantment<SoakedAttackPotion>),
        new(56, typeof(SkillPotion), typeof(SoakedSkillPotion), "技能药水", "将随机一张技能牌加入你的手牌。", "从2张随机技能牌中选择1张加入你的手牌。", ModelDb.Potion<SkillPotion>, ModelDb.Enchantment<SoakedSkillPotion>),
        new(57, typeof(PowerPotion), typeof(SoakedPowerPotion), "能力药水", "将随机一张能力牌加入你的手牌。", "从2张随机能力牌中选择1张加入你的手牌。", ModelDb.Potion<PowerPotion>, ModelDb.Enchantment<SoakedPowerPotion>),
        new(58, typeof(ColorlessPotion), typeof(SoakedColorlessPotion), "无色药水", "将随机一张无色牌加入你的手牌。", "从2张随机无色牌中选择1张加入你的手牌。", ModelDb.Potion<ColorlessPotion>, ModelDb.Enchantment<SoakedColorlessPotion>),
        new(59, typeof(Duplicator), typeof(SoakedDuplicator), "复制药水", "本回合，你打出的下一张耗能不高于1的牌会额外打出一次。", "本回合，你打出的下一张耗能不高于2的牌会额外打出一次。", ModelDb.Potion<Duplicator>, ModelDb.Enchantment<SoakedDuplicator>),
        new(60, typeof(SoldiersStew), typeof(SoakedSoldiersStew), "士兵炖汤", "本场战斗中，所有名字含“打击”的牌获得重放：1。当你打出非攻击牌时失效。", "本场战斗中，所有名字含“打击”的牌获得重放：1。当你打出不含“打击”的攻击牌时失效。", ModelDb.Potion<SoldiersStew>, ModelDb.Enchantment<SoakedSoldiersStew>),
        new(61, typeof(WeakPotion), typeof(SoakedWeakPotion), "虚弱药水", "给予1层虚弱。", "给予1层虚弱。在你的下个回合开始前，有虚弱状态的敌人造成的攻击伤害降低40%。", ModelDb.Potion<WeakPotion>, ModelDb.Enchantment<SoakedWeakPotion>),
        new(62, typeof(VulnerablePotion), typeof(SoakedVulnerablePotion), "易伤药水", "给予1层易伤。", "给予1层易伤。本回合有易伤状态的敌人受到的攻击伤害增加75%。", ModelDb.Potion<VulnerablePotion>, ModelDb.Enchantment<SoakedVulnerablePotion>),
        new(63, typeof(BeetleJuice), typeof(SoakedBeetleJuice), "甲虫汁", "目标敌人的攻击在下1个回合中造成的伤害减少30%。", "目标敌人的攻击在下2个回合中造成的伤害减少30%。", ModelDb.Potion<BeetleJuice>, ModelDb.Enchantment<SoakedBeetleJuice>),
        new(64, typeof(ShacklingPotion), typeof(SoakedShacklingPotion), "镣铐药水", "所有敌人在这个回合失去3点力量。", "所有敌人在这个回合失去4点力量。", ModelDb.Potion<ShacklingPotion>, ModelDb.Enchantment<SoakedShacklingPotion>),
        new(65, typeof(PotionOfBinding), typeof(SoakedPotionOfBinding), "缚魂药水", "给予一名随机敌人1层虚弱和1层易伤。", "给予一名敌人1层虚弱和1层易伤（若卡牌没有有效敌方目标，则随机选择一名敌人）。", ModelDb.Potion<PotionOfBinding>, ModelDb.Enchantment<SoakedPotionOfBinding>),
        new(66, typeof(EntropicBrew), typeof(SoakedEntropicBrew), "混沌药水", "随机触发一种已支持药水的浸泡效果；不会选到混沌药水自身。", "随机触发一种已支持药水的升级浸泡效果；不会选到混沌药水自身。", ModelDb.Potion<EntropicBrew>, ModelDb.Enchantment<SoakedEntropicBrew>),
        new(67, typeof(DistilledChaos), typeof(SoakedDistilledChaos), "精炼混沌", "打出你抽牌堆顶部的1张牌。", "打出你抽牌堆顶部的1张牌。在下个回合开始时，再打出你抽牌堆顶部的1张牌。", ModelDb.Potion<DistilledChaos>, ModelDb.Enchantment<SoakedDistilledChaos>),
    };

    public static SoakDefinition? Find(PotionModel potion) => All.FirstOrDefault(d => d.PotionType == potion.GetType());
    public static SoakDefinition Get(int id) => All.Single(d => d.Id == id);
}

public sealed class SoakedExplosiveAmpoule : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(1); }
public sealed class SoakedBlockPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(8); }
public sealed class SoakedFirePotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(2); }
public sealed class SoakedFlexPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(19); }
public sealed class SoakedStrengthPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(20); }
public sealed class SoakedDexterityPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(21); }
public sealed class SoakedEnergyPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(28); }
public sealed class SoakedSpeedPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(22); }
public sealed class SoakedWeakPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(61); }
public sealed class SoakedSwiftPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(33); }
public sealed class SoakedVulnerablePotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(62); }
public sealed class SoakedBloodPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(9); }
public sealed class SoakedPoisonPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(3); }
public sealed class SoakedStarPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(29); }
public sealed class SoakedPotionOfDoom : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(4); }
public sealed class SoakedFocusPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(23); }
public sealed class SoakedFortifier : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(10); }
public sealed class SoakedLiquidBronze : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(11); }
public sealed class SoakedClarity : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(34); }
public sealed class SoakedRadiantTincture : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(30); }
public sealed class SoakedBlessingOfTheForge : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(46); }
public sealed class SoakedHeartOfIron : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(12); }
public sealed class SoakedStableSerum : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(35); }
public sealed class SoakedPowderedDemise : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(5); }
public sealed class SoakedRegenPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(13); }
public sealed class SoakedAshwater : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(36); }
public sealed class SoakedCunningPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(47); }
public sealed class SoakedKingsCourage : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(48); }
public sealed class SoakedBoneBrew : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(49); }
public sealed class SoakedPotionOfCapacity : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(31); }
public sealed class SoakedGigantificationPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(24); }
public sealed class SoakedEntropicBrew : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(66); }
public sealed class SoakedBeetleJuice : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(63); }
public sealed class SoakedDistilledChaos : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(67); }
public sealed class SoakedShacklingPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(64); }
public sealed class SoakedShipInABottle : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(14); }
public sealed class SoakedSneckoOil : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(37); }
public sealed class SoakedCosmicConcoction : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(50); }
public sealed class SoakedPotOfGhouls : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(51); }
public sealed class SoakedEssenceOfDarkness : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(32); }
public sealed class SoakedGlowwaterPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(38); }
public sealed class SoakedFoulPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(6); }
public sealed class SoakedPotionShapedRock : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(7); }
public sealed class SoakedLiquidMemories : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(39); }
public sealed class SoakedDropletOfPrecognition : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(40); }
public sealed class SoakedTouchOfInsanity : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(41); }
public sealed class SoakedPrecisionPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(25); }
public sealed class SoakedLuckyTonic : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(15); }
public sealed class SoakedMazalethsGift : SoakedEnchantment
{
    public override SoakDefinition Definition => SoakCatalog.Get(26);
    public override string TriggerText => "每回合首次打出时";

    // Only this potion refreshes on its owner's next turn; all other soaks
    // remain spent until the next combat.
    public override Task AfterPlayerTurnStartEarly(PlayerChoiceContext choiceContext, Player player)
    {
        if (HasCard && Card.Owner == player) ResetUsed();
        return Task.CompletedTask;
    }
}
public sealed class SoakedOrobicAcid : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(52); }
public sealed class SoakedPotionOfBinding : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(65); }
public sealed class SoakedAmbergris : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(42); }
public sealed class SoakedBottledPotential : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(43); }
public sealed class SoakedBottledSong : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(53); }
public sealed class SoakedCrystallineEuphoria : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(54); }
public sealed class SoakedFruitJuice : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(16); }
public sealed class SoakedFyshOil : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(27); }
public sealed class SoakedGamblersBrew : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(44); }
public sealed class SoakedGhostInAJar : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(17); }
public sealed class SoakedAttackPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(55); }
public sealed class SoakedSkillPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(56); }
public sealed class SoakedPowerPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(57); }
public sealed class SoakedColorlessPotion : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(58); }
public sealed class SoakedCureAll : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(45); }
public sealed class SoakedDuplicator : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(59); }
public sealed class SoakedFairyInABottle : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(18); }
public sealed class SoakedSoldiersStew : SoakedEnchantment { public override SoakDefinition Definition => SoakCatalog.Get(60); }
