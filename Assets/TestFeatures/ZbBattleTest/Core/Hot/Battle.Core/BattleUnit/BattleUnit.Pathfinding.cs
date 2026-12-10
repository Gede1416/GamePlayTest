using System.Collections.Generic;

namespace ZbBattleTest.Core
{
    public partial class BattleUnit
    {
        public List<MapCellForPathFinding> Pathfinding(MapCellForPathFinding source, MapCellForPathFinding target, List<MapCellForPathFinding> targetPosList)
        {
            try
            {
                BattleMap.DecUnitOccupiedTimes(this, Pos); // 释放当前位置及外围占格

                var ptah = BattleMap.FindPath(source, target, targetPosList, this);

                if (ptah == null || ptah.Count < 2)
                {
                    return null;
                }

                return ptah.GetRange(1, ptah.Count - 1);
            }
            finally
            {
                BattleMap.IncUnitOccupiedTimes(this, Pos); // 占用当前位置及外围占格
            }
        }

        public List<MapCellForPathFinding> GetTargetPosList()
        {
            if (State == BattleUnitState.Recalling)
            {
                return BattleMap.EntranceList;
            }

            var target = GetClosestEnemyUnit();
            if (target == null)
            {
                return null;
            }

            var targetPos = GetClosestOccupiedCell(target);
            return BattleMap.GetPendingTargetPosList(targetPos, AttackRange, this);
        }

        public MapCellForPathFinding GetTargetPos()
        {
            if (State == BattleUnitState.Recalling)
            {
                return BattleMap.EntranceList[0];
            }

            var target = GetClosestEnemyUnit();
            if (target == null)
            {
                return null;
            }

            return GetClosestOccupiedCell(target);
        }
    }
}
