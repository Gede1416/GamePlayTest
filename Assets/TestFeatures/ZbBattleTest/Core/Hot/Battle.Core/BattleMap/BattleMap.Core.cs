using System;
using System.Collections.Generic;
using System.Numerics;

namespace ZbBattleTest.Core
{
    public partial class BattleMap
    {
        public readonly List<BattleUnit> Units = new();

        public readonly List<BattleUnit> HighPriorityUnits = new(); // 英雄优先攻击的目标

        public BattleUnit GetUnit(BattleUnitUuid unitIUuid, bool tryGet = false)
        {
            var battleUnit = Units.Find(unit => unit.Uuid.Equals(unitIUuid));
            if (battleUnit == null)
            {
                if (!tryGet) LogAdapter.Error($"[GetUnit] can not found unit:{unitIUuid} in battleMap:{Id}");
            }

            return battleUnit;
        }

        public List<BattleUnit> GetUnits()
        {
            return Units;
        }

        public void AddUnit(BattleUnit battleUnit, long actionTime)
        {
            Units.Add(battleUnit);
            IncUnitOccupiedTimes(battleUnit, battleUnit.Pos);

            try
            {
                IsMonsterExtraBonusEffecting = true;
                battleUnit.UpdateFinalAttribute(actionTime);
            }
            finally
            {
                IsMonsterExtraBonusEffecting = false;
            }

            battleUnit.CastPassiveSkill(actionTime);
            battleUnit.CastActiveSkill(actionTime);

            // 没有攻击目标的, 检查能否设置我为攻击目标
            foreach (var unit in Units)
            {
                if (unit.Target == null && unit.CanAttackUnit(battleUnit))
                {
                    unit.SetTarget(battleUnit, actionTime);
                }
            }

            battleUnit.SearchTarget(actionTime);
        }

        /// <summary>
        /// 按类型选择目标，指定目标只查询一次并跳过失效单位。
        /// </summary>
        public List<BattleUnit> GetUnitsInRange(MapCellForPathFinding pos, int range,
            BattleUnit source, int targetType, BattleUnitUuid targetUnitUuid)
        {
            var result = ListPool<BattleUnit>.Get();

            var lowestHpPercent = BigInteger.Zero;
            BattleUnit lowestHpPercentUnit = null;

            var highestHpPercent = BigInteger.Zero;
            BattleUnit highestHpPercentUnit = null;
                        
            foreach (var unit in Units)
            {
                if (GetDistance(pos, unit.Pos) > range) continue;
                switch (targetType)
                {
                    case (int)BuffSelectTargetType.Self:
                        result.Add(source);
                        return result;
                    case (int)BuffSelectTargetType.AllyInArea:
                        if (!BattleUnit.IsEnemyUnit(source.Uuid.Type, unit)) result.Add(unit);
                        break;
                    case (int)BuffSelectTargetType.SelfAndAllyInArea:
                        if (!BattleUnit.IsEnemyUnit(source.Uuid.Type, unit) && !unit.Uuid.Equals(source.Uuid)) result.Add(unit);
                        break;
                    case (int)BuffSelectTargetType.AllyInAreaLowestHpPercent:
                        
                        if (BattleUnit.IsEnemyUnit(source.Uuid.Type, unit)) continue;
                        var hpPercent = unit.Hp * 10000 / unit.FinalAttribute.GetValue(AttributeId.MaxHp);
                        if (lowestHpPercentUnit == null || hpPercent < lowestHpPercent)
                        {
                            lowestHpPercent = hpPercent;
                            lowestHpPercentUnit = unit;
                        }
                        break;
                    case (int)BuffSelectTargetType.AllyInAreaHighestHpPercent:
                        if (BattleUnit.IsEnemyUnit(source.Uuid.Type, unit)) continue;
                        var hpPercent2 = unit.Hp * 10000 / unit.FinalAttribute.GetValue(AttributeId.MaxHp);
                        if (highestHpPercentUnit == null || hpPercent2 > highestHpPercent)
                        {
                            highestHpPercent = hpPercent2;
                            highestHpPercentUnit = unit;
                        }
                        break;
                    case (int)BuffSelectTargetType.Target:
                        if (targetUnitUuid.Equals(BattleUnitUuid.Empty)) return result;
                        var target = GetUnit(targetUnitUuid, true);
                        if (target != null && target.State == BattleUnitState.None)
                        {
                            result.Add(target);
                        }
                        return result;
                    case (int)BuffSelectTargetType.EnemyInArea:
                        if (BattleUnit.IsEnemyUnit(source.Uuid.Type, unit)) result.Add(unit);
                        break;
                    case (int)BuffSelectTargetType.EnemyInAreaLowestHpPercent:
                        if (!BattleUnit.IsEnemyUnit(source.Uuid.Type, unit)) continue;
                        var hpPercent3 = unit.Hp * 10000 / unit.FinalAttribute.GetValue(AttributeId.MaxHp);
                        if (lowestHpPercentUnit == null || hpPercent3 < lowestHpPercent)
                        {
                            lowestHpPercent = hpPercent3;
                            lowestHpPercentUnit = unit;
                        }
                        break;
                    case (int)BuffSelectTargetType.EnemyInAreaHighestHpPercent:
                        if (!BattleUnit.IsEnemyUnit(source.Uuid.Type, unit)) continue;
                        var hpPercent4 = unit.Hp * 10000 / unit.FinalAttribute.GetValue(AttributeId.MaxHp);
                        if (highestHpPercentUnit == null || hpPercent4 > highestHpPercent)
                        {
                            highestHpPercent = hpPercent4;
                            highestHpPercentUnit = unit;
                        }
                        break;
                    default:
                        LogAdapter.Error($"SelectTargets unknown Target: {targetType}");
                    break;
                }
            }

            if (lowestHpPercentUnit != null)
            {
                if (targetType == (int)BuffSelectTargetType.AllyInAreaLowestHpPercent || targetType == (int)BuffSelectTargetType.EnemyInAreaLowestHpPercent)
                {
                    result.Add(lowestHpPercentUnit);
                }
            }

            if (highestHpPercentUnit != null)
            {
                if (targetType == (int)BuffSelectTargetType.AllyInAreaHighestHpPercent || targetType == (int)BuffSelectTargetType.EnemyInAreaHighestHpPercent)
                {
                    result.Add(highestHpPercentUnit);
                }
            }
            return result;
        }

        public void Destroy(long actionTime)
        {
            StopUnitReplacePlans();

            for (var i = Units.Count - 1; i >= 0; i--)
            {
                var battleUnit = Units[i];
                battleUnit.BeforeRemovedFromBattleMap(actionTime);
                Units.RemoveAt(i);
            }

            foreach (var flyingBuff in FlyingBuffs)
            {
                CancelFlyingBuff(flyingBuff);
            }

            FlyingBuffs.Clear();

            CancelNextUpdate();
            
            if (ShowBattleMapFinishedTime != 0)
            {
                TaskScheduler.Cancel(new BattleMapShowFinishedTask() { MapId = Id }, ShowBattleMapFinishedTime);
            }

            BattleMaps.Remove(Id);
        }

        public void CheckBattleMapFinished()
        {
            if (BattleResult != BattleResult.None) return;

            if (EndTime == 0) return;

            var heroCount = 0;
            var enemyCount = 0;
            foreach (var unit in Units)
            {
                if (unit.Uuid.Type == BattleUnitType.Hero) heroCount++;
                else enemyCount++;
            }

            if (heroCount == 0)
            {
                BattleResult = BattleResult.Lose;
            }
            else if (enemyCount == 0)
            {
                BattleResult = BattleResult.Win;
            }
        }
    }

    public struct BattleMapEndTask : IScheduledTask, IEquatable<BattleMapEndTask>
    {
        public uint MapId;

        public void Execute(long expireTime)
        {
            var battleMap = BattleMap.GetBattleMap(MapId);
            battleMap?.Destroy(expireTime);
            if (battleMap != null) battleMap.BattleResult = BattleResult.Draw;
        }

        public bool Equals(BattleMapEndTask other)
        {
            return MapId == other.MapId;
        }

        public override bool Equals(object obj)
        {
            return obj is BattleMapEndTask other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (int)MapId;
        }
    }
}
