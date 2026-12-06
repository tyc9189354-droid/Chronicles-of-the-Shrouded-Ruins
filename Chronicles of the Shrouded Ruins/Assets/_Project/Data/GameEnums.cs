namespace ShroudedRuins.Data
{
    public enum EraRealm
    {
        DaHuang = 0, // 大荒古域
        Beidou = 1,  // 北斗星域
        Kunlun = 2   // 崑崙場域
    }

    public enum CultivationPathType
    {
        LuanGu = 0,  // 亂古法
        MiJing = 1,  // 秘境法
        JinHua = 2   // 進化路
    }

    public enum BreakthroughMode
    {
        Steady = 0,        // 穩健突破
        ExtremeRealm = 1,  // 衝擊極境
        ExternalForce = 2  // 外物強破
    }

    /// <summary>
    /// Distinguishes direct interruptible hits from periodic field DOTs (No Super Armor rule).
    /// </summary>
    public enum DamageNature
    {
        DirectHit = 0,     // 直接招式／落雷命中：依正常受擊、硬直或擊退結算
        PeriodicField = 1  // 3D 場域陣紋／持續 DOT：僅扣血與減益，不觸發受擊打斷
    }

    public enum ItemCategory
    {
        EssenceBlood = 0,    // 精血
        SourceStone = 1,     // 源石
        Pollen = 2,          // 花粉
        FormationMedium = 3, // 陣紋媒介
        Elixir = 4           // 丹藥
    }

    public enum StatType
    {
        MaxHealth = 0,
        MaxQi = 1,
        AttackPower = 2,
        Defense = 3,
        MoveSpeed = 4,
        CastSpeed = 5,
        CritRate = 6,
        DaoPurityBonus = 7
    }

    public enum ModifierOp
    {
        Flat = 0,
        PercentAdd = 1,
        PercentMult = 2
    }

    public enum CombatState
    {
        Idle = 0,
        Charging = 1,
        Windup = 2,
        Active = 3,
        Recovery = 4,
        Staggered = 5
    }

    public enum ConditionType
    {
        None = 0,
        MinRealmLevel = 1,
        HasCultivationPath = 2,
        HasTreasure = 3,
        HasItem = 4,
        KarmaFlag = 5,
        KarmaRelationMin = 6,
        All = 7,
        Any = 8,
        WorldMetricMin = 9,
        WorldMetricMax = 10
    }

    public enum DispositionAlignment
    {
        Neutral = 0,
        Friendly = 1,
        Malicious = 2
    }

    public enum BeastIntelligenceTier
    {
        Feral = 0,
        HighIntelligence = 1
    }

    public enum WorldEventPhase
    {
        Inactive = 0,
        Omen = 1,
        ActiveAssault = 2,
        Resolved = 3
    }

    public enum WorldMetricType
    {
        VillageProsperity = 0,      // 石村繁榮度
        EvilNpcActivity = 1,        // 邪修活躍度
        IntelligentBeastTrust = 2,  // 高靈智凶獸信任度
        ForbiddenZoneAgitation = 3, // 禁區躁動值
        BeastTidePressure = 4,      // 獸潮壓力值
        VillageDefenseReadiness = 5 // 石村守備度
    }
}
