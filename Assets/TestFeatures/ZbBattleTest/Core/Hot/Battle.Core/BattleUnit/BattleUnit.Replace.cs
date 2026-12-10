namespace ZbBattleTest.Core
{
    /// <summary>
    /// 执行战斗中的单位属性替换。
    /// </summary>
    public partial class BattleUnit
    {
        /// <summary>
        /// 覆盖计划传入的属性和加成, 保留当前血量及未传入的键, 同步攻速回合和血量上限表现。
        /// </summary>
        internal void ReplaceAttributes(BattleUnitData data, long actionTime)
        {
            var oldAs = FinalAttribute.GetValue(AttributeId.As);
            var oldMaxHp = FinalAttribute.GetValue(AttributeId.MaxHp);

            // 替换数据是部分属性的最终取值, 不清空旧属性, 也不使用缺省的 Hp 覆盖当前血量。
            UpdateAttributes(data, updateHp: false);

            if (oldAs != FinalAttribute.GetValue(AttributeId.As))
            {
                UpdateRoundTimeAfterAsChanged(actionTime);
            }
            if (oldMaxHp != FinalAttribute.GetValue(AttributeId.MaxHp))
            {
                BattleMap.OutputBattleUnitMaxHpChange(this, actionTime);
            }
        }
    }
}
