using System;
using System.Collections.Generic;

namespace ZbBattleTest.Core
{
    public partial class BattleUnit
    {
        public BattleMap BattleMap;

        public MapCellForPathFinding Pos;

        public bool IsMoving = false;

        public BattleUnitMoveData MoveData = new();

        public BattleUnitState State = BattleUnitState.None;

        public BattleUnitUuid Killer = BattleUnitUuid.Empty;

        public long NextMoveTime;

        public long GetUnitMoveTime()
        {
            var moveSpeed = FinalAttribute.GetValue(AttributeId.Ms);
            if (moveSpeed <= 0)
            {
                return 0;
            }

            return (long)((1000 * LocalBattleData.MoveIntervalNumerator + moveSpeed - 1) / moveSpeed);
        }

        public abstract void NextMove(long actionTime);

        public bool Move(MapCellForPathFinding targetPos, List<MapCellForPathFinding> targetPosList, MoveAction moveAction, long actionTime)
        {
            if (targetPos == null || targetPosList == null || targetPosList.Count == 0)
            {
                return false;
            }

            if (moveAction != MoveAction.MoveToAttack)
            {
                moveAttackTarget = null;
                minMoveAttackDistance = int.MaxValue;
            }

            if (targetPosList.Contains(Pos) &&
                (!BattleMap.HasHeroDefenseLimit(this) || BattleMap.IsInsideDefenseArea(Pos)))
            {
                Arrived(actionTime);
                return true;
            }

            var path = Pathfinding(Pos, targetPos, targetPosList);
            if (path == null)
            {
                NextMoveTime = actionTime + 10000; // 10秒后重试寻路
                LogAdapter.Debug($"[BattleUnit.Move] unit:{Uuid} can not find path from {Pos.X}, {Pos.Y},  to targetPos:{targetPos.X}, {targetPos.Y}");
                return false;
            }


            if (IsMoving)
            {
                if (MoveData.Target.Equals(Pos) == false)
                {
                    BattleMap.DecUnitOccupiedTimes(this, MoveData.Target);
                }

                (int X, int Y) currentDir = (MoveData.Target.X - MoveData.Source.X, MoveData.Target.Y - MoveData.Source.Y);
                var moveTime = MoveData.MoveTime;

                if (!Pos.Equals(MoveData.Source))
                {
                    currentDir = (MoveData.Source.X - MoveData.Target.X, MoveData.Source.Y - MoveData.Target.Y);
                    moveTime = actionTime - (MoveData.ArrivalTime - actionTime);
                }

                var unitMoveTime = MoveData.ArrivalTime - MoveData.MoveTime;

                (int X, int Y) nextDir = (path[0].X - Pos.X, path[0].Y - Pos.Y);

                CancelMoveTask();
                MoveData.Reset();

                if (currentDir == nextDir)
                {
                    MoveData.MoveAction = moveAction;
                    MoveData.MoveTime = moveTime;
                    MoveData.ArrivalTime = MoveData.MoveTime + unitMoveTime;
                    MoveData.ExpirationTime = MoveData.MoveTime + unitMoveTime / 2;

                    MoveData.Source = Pos;
                    MoveData.Target = path[0];
                    MoveData.NextPath = path.GetRange(1, path.Count - 1);

                    BattleMap.IncUnitOccupiedTimes(this, MoveData.Target);

                    ScheduleMoveTask();
                }
                else
                {
                    MoveData.MoveAction = moveAction;
                    MoveData.MoveTime = moveTime;
                    MoveData.ArrivalTime = MoveData.MoveTime + unitMoveTime;
                    MoveData.ExpirationTime = MoveData.MoveTime + unitMoveTime;

                    MoveData.Source = BattleMap.LogicMap.Cells[Pos.X + currentDir.X, Pos.Y + currentDir.Y];
                    MoveData.Target = Pos;
                    MoveData.NextPath = path;

                    ScheduleMoveTask();
                }

                BattleMap.OutputBattleUnitMoveData(this);
                return true;
            }

            BeforeMove(actionTime);

            IsMoving = true;
            MoveData.MoveAction = moveAction;
            MoveData.NextPath = path;
            StartNextMove(actionTime);

            return true;
        }

        public void BeforeMove(long actionTime)
        {
            if (Target != null)
            {
                ClearTarget(actionTime);
            }

            CleanBattleRound(actionTime);
        }

        public void FinishCurrentMoveState(long actionTime)
        {
            // 模式或范围可能在移动过程中改变，提交逻辑位置前再检查一次。
            if (!BattleMap.CanMoveWithinDefenseArea(this, Pos, MoveData.Target))
            {
                StopMove(actionTime);
                return;
            }

            if (MoveData.ExpirationTime != MoveData.ArrivalTime) // 进入下一个格子边界
            {
                BattleMap.DecUnitOccupiedTimes(this, MoveData.Source); // 释放上一个中心及外围占格

                Pos = MoveData.Target; // 更新位置
                MoveData.ExpirationTime = MoveData.ArrivalTime; // 更新 MoveState

                ScheduleMoveTask();

                OnPosChanged(actionTime);
                return;
            }

            if (BattleMap.Units.Find(CanAttackUnit) != null)
            {
                StopMove(actionTime);
                return;
            }

            // 走到格子中心后再检查追击距离，避免在半格移动中重排占格和移动任务。
            if (TryRepathWhenTargetGetsFarther(actionTime)) return;

            if (MoveData.NextPath.Count == 0)
            {
                Arrived(actionTime);
                return;
            }

            StartNextMove(actionTime);
        }

        public void StartNextMove(long actionTime)
        {
            var unitMoveTime = GetUnitMoveTime();
            if (unitMoveTime == 0)
            {
                StopMove(actionTime);
                return;
            }

            if (!BattleMap.IsPassable(Pos, MoveData.NextPath[0]) ||
                !BattleMap.CanMoveWithinDefenseArea(this, Pos, MoveData.NextPath[0]))
            {
                StopMove(actionTime);
                return;
            }

            var source = Pos;
            var path = MoveData.NextPath;


            BattleMap.IncUnitOccupiedTimes(this, path[0]); // 占用下一个中心及外围占格

            MoveData.Source = source;
            MoveData.Target = path[0];
            MoveData.NextPath = path.GetRange(1, path.Count - 1);

            if (BattleMap.IsDiagonalDirection((MoveData.Target.X - MoveData.Source.X, MoveData.Target.Y - MoveData.Source.Y)))
            {
                unitMoveTime = unitMoveTime * 1414 / 1000;
            }

            MoveData.MoveTime = actionTime;
            MoveData.ArrivalTime = actionTime + unitMoveTime;
            MoveData.ExpirationTime = actionTime + unitMoveTime / 2;

            BattleMap.OutputBattleUnitMoveData(this);

            ScheduleMoveTask();
        }

        public void Arrived(long actionTime)
        {
            StopMove(actionTime);

            if (State == BattleUnitState.Recalling)
            {
                BeforeRemovedFromBattleMap(actionTime);
                BattleMap.Units.Remove(this);
                BattleMap.OutputBattleUnitLeaveBattleMap(this, actionTime);
            }
        }

        public void OnPosChanged(long actionTime)
        {
            // 之前设置我为目标的, 检查能否还能攻击我
            for (var i = AttackingMeUnits.Count - 1; i >= 0; i--)
            {
                var attackingMeUnit = AttackingMeUnits[i];
                if (!attackingMeUnit.CanAttackUnit(this))
                {
                    attackingMeUnit.ClearTarget(actionTime);
                    attackingMeUnit.SearchTarget(actionTime);
                }
            }

            // 没有攻击目标的, 检查能否设置我为攻击目标
            foreach (var battleUnit in BattleMap.Units)
            {
                if (battleUnit.Target == null && battleUnit.CanAttackUnit(this))
                {
                    battleUnit.SetTarget(this, actionTime);
                }
            }
        }

        /// <summary>
        /// 停止移动时取消尚未执行的任务，再清理移动状态。
        /// </summary>
        public void StopMove(long actionTime)
        {
            CancelMoveTask();
            IsMoving = false;
            moveAttackTarget = null;
            minMoveAttackDistance = int.MaxValue;

            if (MoveData.ArrivalTime != MoveData.ExpirationTime)
            {
                BattleMap.DecUnitOccupiedTimes(this, MoveData.Target);
            }

            if (MoveData.MoveAction == MoveAction.Patrol && this is Monster monster)
            {
                monster.NextPatrolTime = actionTime + 3000;
            }

            MoveData.Reset();

            SearchTarget(actionTime);
        }


        public void ScheduleMoveTask()
        {
            BattleMap.TaskScheduler.Schedule(new BattleUnitMoveTask { MapId = BattleMap.Id, UnitUuid = Uuid }, MoveData.ExpirationTime);
        }

        public void CancelMoveTask()
        {
            BattleMap.TaskScheduler.Cancel(new BattleUnitMoveTask { MapId = BattleMap.Id, UnitUuid = Uuid }, MoveData.ExpirationTime);
        }

        /// <summary>判断能否主动攻击目标，法阵只作为受击对象。</summary>
        public bool CanAttackUnit(BattleUnit other)
        {
            if (Uuid.Type == BattleUnitType.DefenseTarget) return false;

            if (State != BattleUnitState.None || other.State != BattleUnitState.None) return false;

            if (!CanFindEnemyUnit(other)) return false;

            if (IsMonsterStrikeAttacker)
            {
                // 来袭怪物必须先进入守护圆（含边界），才允许攻击英雄或法阵。
                if (!BattleMap.IsInsideDefenseArea(Pos)) return false;

                // 即使法阵已经在攻击距离内，视野内仍有英雄时也应先追击英雄。
                if (other.Uuid.Type == BattleUnitType.Hero && this is Monster monster &&
                    BattleMap.GetDistance(Pos, GetClosestOccupiedCell(other)) > monster.Sight) return false;
                if (other.Uuid.Type == BattleUnitType.DefenseTarget &&
                    GetMonsterStrikeTarget()?.Uuid.Type == BattleUnitType.Hero) return false;
            }

            var targetPos = GetClosestOccupiedCell(other);
            var distance = BattleMap.GetDistance(Pos, targetPos);
            return distance <= AttackRange; // 超出攻击距离
        }

        private bool IsMonsterStrikeAttacker => BattleMap.IsInMonsterStrike &&
            (Uuid.Type == BattleUnitType.Monster || Uuid.Type == BattleUnitType.Boss); // 来袭模式中的敌方单位

        /// <summary>统一过滤失效单位、友军和英雄索敌圆外的目标。</summary>
        private bool CanFindEnemyUnit(BattleUnit other)
        {
            if (other.State != BattleUnitState.None || !IsEnemyUnit(Uuid.Type, other)) return false;
            if (!BattleMap.IsInMonsterStrike || Uuid.Type != BattleUnitType.Hero) return true;

            // 圈外英雄先完成集合；索敌半径独立于活动半径，圆心均为守护位置。
            var center = BattleMap.DefenseTargetPos;
            return BattleMap.IsInsideDefenseArea(Pos) &&
                   BattleMap.IsInsideCircle(other.Pos.X, other.Pos.Y, center.X, center.Y, BattleMap.TargetFindingRadius);
        }

        /// <summary>优先寻找自身视野内的英雄；没有可选英雄时，寻找最近的守护目标。</summary>
        private BattleUnit GetMonsterStrikeTarget()
        {
            BattleUnit closestHero = null;
            BattleUnit closestDefense = null;
            int heroDistance = int.MaxValue;
            int defenseDistance = int.MaxValue;
            int sight = this is Monster monster ? monster.Sight : int.MaxValue;
            foreach (var unit in BattleMap.Units)
            {
                if (!CanFindEnemyUnit(unit)) continue;
                var distance = BattleMap.GetDistance(Pos, GetClosestOccupiedCell(unit));
                if (unit.Uuid.Type == BattleUnitType.Hero && distance <= sight && distance < heroDistance)
                {
                    closestHero = unit;
                    heroDistance = distance;
                }
                else if (unit.Uuid.Type == BattleUnitType.DefenseTarget && distance < defenseDistance)
                {
                    closestDefense = unit;
                    defenseDistance = distance;
                }
            }

            return closestHero ?? closestDefense;
        }

        /// <summary>
        /// 获取目标最靠近当前单位的占格
        /// </summary>
        public MapCellForPathFinding GetClosestOccupiedCell(BattleUnit target)
        {
            MapCellForPathFinding closestCell = null;
            int closestDistance = int.MaxValue;
            foreach (var offset in target.OccupiedCellOffsetList)
            {
                int x = target.Pos.X + offset.X;
                int y = target.Pos.Y + offset.Y;
                if (BattleMap.IsOutOfBounds(x, y))
                {
                    continue;
                }

                var cell = BattleMap.LogicMap.Cells[x, y];
                int distance = BattleMap.GetDistance(Pos, cell);
                if (distance >= closestDistance)
                {
                    continue;
                }

                closestCell = cell;
                closestDistance = distance;
            }

            return closestCell ?? target.Pos;
        }


        public BattleUnit GetClosestEnemyUnit()
        {
            if (IsMonsterStrikeAttacker) return GetMonsterStrikeTarget();
            // 索敌寻路用，获取距离当前单位最近的敌方单位，-1表示不限制距离
            return GetClosestEnemyUnitInRange(-1);
        }

        public BattleUnit GetClosestEnemyUnitInAttackRange()
        {
            // 攻击用，获取距离当前单位最近的敌方单位，且距离在攻击范围内
            return GetClosestEnemyUnitInRange(AttackRange);
        }

        /// <summary>
        /// 按配置顺序获取高优先级敌方单位
        /// </summary>
        public BattleUnit GetHighPriorityEnemyUnit()
        {
            foreach (var battleUnit in BattleMap.HighPriorityUnits)
            {
                if (!BattleMap.Units.Contains(battleUnit)) continue;
                if (!CanFindEnemyUnit(battleUnit)) continue;
                return battleUnit;
            }

            return null;
        }

        public BattleUnit GetClosestEnemyUnitInRange(int range)
        {
            BattleUnit closestUnit = null;
            var closestDistance = int.MaxValue;
            foreach (var battleUnit in BattleMap.Units)
            {
                if (!CanFindEnemyUnit(battleUnit)) continue;
                var targetPos = GetClosestOccupiedCell(battleUnit);
                var distance = BattleMap.GetDistance(Pos, targetPos);
                if (range != -1 && distance > range) continue;

                // 来袭怪物的英雄优先级高于守护目标，距离只在同优先级内比较。
                if (IsMonsterStrikeAttacker && closestUnit != null && battleUnit.Uuid.Type != closestUnit.Uuid.Type)
                {
                    if (battleUnit.Uuid.Type != BattleUnitType.Hero) continue;
                }
                else if (distance >= closestDistance)
                {
                    continue;
                }

                closestDistance = distance;
                closestUnit = battleUnit;
            }

            return closestUnit;
        }

        /// <summary>来袭怪物先进入守护圆，再按原有优先级移动到攻击位置。</summary>
        public void MoveToAttackClosestEnemy(long actionTime)
        {
            if (IsMonsterStrikeAttacker && !BattleMap.IsInsideDefenseArea(Pos))
            {
                // 圈外不追击途中的英雄，先寻找守护圆内可到达的落脚点。
                Move(BattleMap.DefenseTargetPos,
                    BattleMap.GetPendingTargetPosList(BattleMap.DefenseTargetPos, BattleMap.DefenseRadius, this),
                    MoveAction.MoveToTargetPos, actionTime);
                return;
            }

            var target = GetClosestEnemyUnit();
            if (target == null) return;

            MoveToAttackEnemy(target, actionTime);
        }

        /// <summary>记录追击中的最小距离，距离增大时从当前格子重新规划路径。</summary>
        private bool TryRepathWhenTargetGetsFarther(long actionTime)
        {
            if (MoveData.MoveAction != MoveAction.MoveToAttack || moveAttackTarget == null) return false;

            var target = moveAttackTarget;
            // 目标已经离场或失效时结束旧追击，交给原有决策流程选择后续行为。
            if (!BattleMap.Units.Contains(target) || !CanFindEnemyUnit(target))
            {
                StopMove(actionTime);
                return true;
            }

            var distance = BattleMap.GetDistance(Pos, GetClosestOccupiedCell(target));
            if (distance < minMoveAttackDistance)
            {
                minMoveAttackDistance = distance;
                return false;
            }

            if (distance == minMoveAttackDistance) return false;

            // 距离变大后丢弃旧路径；重新寻路成功时以当前距离开始新一轮比较。
            StopMove(actionTime);
            if (Target == null) MoveToAttackEnemy(target, actionTime);
            return true;
        }

        /// <summary>按单位活动范围选择攻击落脚点，并记录追击目标以便目标变化时重新寻路。</summary>
        protected void MoveToAttackEnemy(BattleUnit target, long actionTime)
        {
            var targetPos = GetClosestOccupiedCell(target);
            if (Move(targetPos, BattleMap.GetPendingTargetPosList(targetPos, AttackRange, this), MoveAction.MoveToAttack, actionTime))
            {
                moveAttackTarget = IsMoving ? target : null;
                minMoveAttackDistance = IsMoving ? BattleMap.GetDistance(Pos, targetPos) : int.MaxValue;
            }
        }


        public static bool IsEnemyUnit(BattleUnitType sourceType, BattleUnit other)
        {
            if (sourceType == BattleUnitType.Hero || sourceType == BattleUnitType.DefenseTarget)
                return other.Uuid.Type != BattleUnitType.Hero && other.Uuid.Type != BattleUnitType.DefenseTarget;
            return other.Uuid.Type == BattleUnitType.Hero || other.Uuid.Type == BattleUnitType.DefenseTarget;
        }
    }

    public class BattleUnitMoveData
    {
        public MoveAction MoveAction;
        public long MoveTime;
        public long ExpirationTime;
        public long ArrivalTime;

        public MapCellForPathFinding Source;
        public MapCellForPathFinding Target;

        public List<MapCellForPathFinding> NextPath;

        public void Reset()
        {
            MoveAction = MoveAction.None;
            MoveTime = 0;
            ExpirationTime = 0;
            ArrivalTime = 0;
            Source = null;
            Target = null;
            NextPath = null;
        }
    }

    public enum MoveAction
    {
        None,
        MoveToTargetPos, // 移动到具体位置
        MoveToAttack, // 攻击 
        Recall, // 召回
        Patrol, // 巡逻
    }

    public struct BattleUnitMoveTask : IScheduledTask, IEquatable<BattleUnitMoveTask>
    {
        public uint MapId;
        public BattleUnitUuid UnitUuid;

        /// <summary>
        /// 仅推进仍处于移动状态且到期时间匹配的当前移动任务。
        /// </summary>
        public void Execute(long expireTime)
        {
            var battleMap = BattleMap.GetBattleMap(MapId);
            var battleUnit = battleMap?.GetUnit(UnitUuid);
            if (battleUnit == null || !battleUnit.IsMoving || battleUnit.MoveData.ExpirationTime != expireTime)
            {
                return;
            }

            battleUnit.FinishCurrentMoveState(expireTime);
        }

        public bool Equals(BattleUnitMoveTask other)
        {
            return MapId == other.MapId && UnitUuid.Equals(other.UnitUuid);
        }

        public override bool Equals(object obj)
        {
            return obj is BattleUnitMoveTask other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(MapId, UnitUuid);
        }
    }
}
