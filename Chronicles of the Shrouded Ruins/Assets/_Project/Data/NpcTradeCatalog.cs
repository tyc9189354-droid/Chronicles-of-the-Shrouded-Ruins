using System;

namespace ShroudedRuins.Data
{
    public enum TradeItemCategory
    {
        CultivationManual = 0,
        Weapon = 1,
        RescueTalisman = 2
    }

    public readonly struct NpcTradeOffer
    {
        public readonly string OfferId;
        public readonly string DisplayName;
        public readonly EraRealm WorldEra;
        public readonly TradeItemCategory Category;
        public readonly CultivationPathType UnlockPath;
        public readonly float BonusDamage;
        public readonly int CostSpiritStones;

        public NpcTradeOffer(
            string offerId,
            string displayName,
            EraRealm worldEra,
            TradeItemCategory category,
            CultivationPathType unlockPath,
            float bonusDamage,
            int costSpiritStones)
        {
            OfferId = offerId;
            DisplayName = displayName;
            WorldEra = worldEra;
            Category = category;
            UnlockPath = unlockPath;
            BonusDamage = bonusDamage;
            CostSpiritStones = costSpiritStones;
        }
    }

    /// <summary>
    /// Defines world-specific cultivation manuals and weapons obtainable via NPC trading.
    /// </summary>
    public static class NpcTradeCatalog
    {
        public const string SpiritStoneItemId = "item_spirit_stone";
        public const string LiuShenLeafItemId = "item_liushen_leaf";
        public const string VillageBoneTalismanItemId = "item_village_bone_talisman";

        public static readonly NpcTradeOffer[] AllOffers =
        {
            // 大荒古域（石村 NPC）
            new NpcTradeOffer("trade_dahuang_luangu", "《亂古法・搬血古經》", EraRealm.DaHuang, TradeItemCategory.CultivationManual, CultivationPathType.LuanGu, 0f, 20),
            new NpcTradeOffer("weapon_dahuang_boneblade", "石村・青銅骨刀", EraRealm.DaHuang, TradeItemCategory.Weapon, CultivationPathType.LuanGu, 12f, 15),
            new NpcTradeOffer("weapon_dahuang_spear", "太古遺種・凶獸骨矛", EraRealm.DaHuang, TradeItemCategory.Weapon, CultivationPathType.LuanGu, 22f, 35),
            new NpcTradeOffer(VillageBoneTalismanItemId, "石村骨符（野外召喚救場）", EraRealm.DaHuang, TradeItemCategory.RescueTalisman, CultivationPathType.LuanGu, 0f, 12),

            // 北斗星域（葉凡等 NPC）
            new NpcTradeOffer("trade_beidou_mijing", "《秘境法・輪海古經》", EraRealm.Beidou, TradeItemCategory.CultivationManual, CultivationPathType.MiJing, 0f, 30),
            new NpcTradeOffer("weapon_beidou_sword", "荒古・玄鐵重劍", EraRealm.Beidou, TradeItemCategory.Weapon, CultivationPathType.MiJing, 28f, 45),

            // 崑崙場域（楚風等 NPC）
            new NpcTradeOffer("trade_kunlun_jinhua", "《進化路・場域祖經》", EraRealm.Kunlun, TradeItemCategory.CultivationManual, CultivationPathType.JinHua, 0f, 30),
            new NpcTradeOffer("weapon_kunlun_blade", "崑崙・靈紋戰刃", EraRealm.Kunlun, TradeItemCategory.Weapon, CultivationPathType.JinHua, 30f, 45)
        };

        public static EraRealm ResolveNpcEra(string npcId)
        {
            if (string.IsNullOrEmpty(npcId)) return EraRealm.DaHuang;
            if (npcId.Contains("yefan", StringComparison.OrdinalIgnoreCase)) return EraRealm.Beidou;
            if (npcId.Contains("chufeng", StringComparison.OrdinalIgnoreCase)) return EraRealm.Kunlun;
            return EraRealm.DaHuang;
        }

        public static NpcTradeOffer[] GetOffersForNpc(string npcId)
        {
            EraRealm era = ResolveNpcEra(npcId);
            var list = new System.Collections.Generic.List<NpcTradeOffer>();
            for (int i = 0; i < AllOffers.Length; i++)
            {
                if (AllOffers[i].WorldEra == era) list.Add(AllOffers[i]);
            }
            return list.ToArray();
        }

        public static bool TryGetOffer(string offerId, out NpcTradeOffer offer)
        {
            for (int i = 0; i < AllOffers.Length; i++)
            {
                if (AllOffers[i].OfferId == offerId)
                {
                    offer = AllOffers[i];
                    return true;
                }
            }
            offer = default;
            return false;
        }
    }
}
