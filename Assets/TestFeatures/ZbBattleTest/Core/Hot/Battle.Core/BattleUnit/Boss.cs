namespace ZbBattleTest.Core
{
    public class Boss : BattleUnit
    {
        public Boss(BattleMap battleMap, BattleUnitData data) : base(battleMap, data)
        {
        }

        public override void OnDead(long actionTime)
        {
            BeforeRemovedFromBattleMap(actionTime);
            BattleMap.Units.Remove(this);
            BattleMap.OutputBattleUnitDead(this, actionTime);
            BattleMap.CheckBattleMapFinished();
        }

        public override void NextMove(long actionTime)
        {
            MoveToAttackClosestEnemy(actionTime);
        }
    }
}