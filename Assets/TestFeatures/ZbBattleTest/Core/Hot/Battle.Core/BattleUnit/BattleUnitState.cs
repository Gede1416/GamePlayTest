namespace ZbBattleTest.Core
{
    public enum BattleUnitState
    {
        None = 0,
        Dead = 1, // 死亡状态
        Recalling = 2, // 召回状态
        Removing = 3 // 从战场移除状态
    }
}