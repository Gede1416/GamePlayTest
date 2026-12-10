
namespace ZbBattleTest.Core
{
    public class Monster : BattleUnit
    {
        public int Sight;
        public MapCellForPathFinding BornPos;
        public long NextPatrolTime; // 下次巡逻时间

        public Monster(BattleMap battleMap, BattleUnitData data) : base(battleMap, data)
        {
            Sight = data.Sight/10;
            BornPos = Pos;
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
            if (BattleMap.IsInMonsterStrike)
            {
                MoveToAttackClosestEnemy(actionTime);
                return;
            }

            if (MoveToAttackCloseTargetInSight(actionTime)) return;
            MoveToRandomPosInSight(actionTime);
        }

        public bool MoveToAttackCloseTargetInSight(long actionTime)
        {
            var target = GetClosestEnemyUnitInRange(Sight);
            if (target == null) return false;

            MoveToAttackEnemy(target, actionTime);
            return true;
        }

        public bool MoveToRandomPosInSight(long actionTime)
        {
            if (NextPatrolTime > actionTime) return false;

            var randomPos = BattleMap.GetRandomPositionInRange(BornPos, LocalBattleData.MonsterPatrolRadius);
            if (randomPos == null) return false;

            Move(randomPos, BattleMap.GetPendingTargetPosList(randomPos, AttackRange), MoveAction.Patrol, actionTime);
            return true;
        }
    }
}
