namespace ZbBattleTest.Core
{
    // BridgeEvent.cs中传递的各种参数

    public enum HpChangeReason
    {
        Unknown = 0, // 其他特殊情况的hp修改（引导、演出之类）先用这个
        Attacked = 1, // 被敌人攻击
        Healed = 2, // 被治疗恢复
        StealingHealed = 3, // 恢复时，偷取了敌人的生命
    }

    public struct HpChangeArgs
    {
        public HpChangeReason Reason;
        /// <summary>攻击/治疗/生命偷取的发起者</summary>
        public BattleUnitUuid SourceUuid;
        /// <summary>被偷取生命的目标; 攻击/治疗现在不填（因为有别的参数给了）</summary>
        public BattleUnitUuid TargetUuid;
    }
}
