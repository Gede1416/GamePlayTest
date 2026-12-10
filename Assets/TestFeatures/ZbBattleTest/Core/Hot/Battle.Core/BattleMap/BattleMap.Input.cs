using System;


namespace ZbBattleTest.Core
{
    /*
    生活区的AI，不写在 Battle.Core 中

    英雄在战斗的时候，可以通过发送指令，让玩家执行撤离操作，等移动到 生活区之后，就由 生活区的AI接管？

    英雄在战斗的时候，当血量低于 xxx 的时候，会触发 BridgeEvent 事件，然后由 生活区的AI 可以给战斗发送指令，让其撤离（回去补血）
    如果在撤离的过程中死掉了，又会触发另外的 BridgeEvent 事件
    等走到门口的时候，就完全🈶生活区 AI 接管，英雄完全脱离战斗

    英雄补血完成之后，由生活区 AI 派遣其去战斗区域，比如就是战斗区域的门口，等走到门口了，调用 Map 的 AddHero 方法，然后由战斗 AI 接管
    */
    public partial class BattleMap
    {
        
        public readonly Bonus MonsterExtraBonus = new();
        public bool IsMonsterExtraBonusEffecting = false; // 
        
        public long ShowBattleMapFinishedTime = 0; // 给客户端展示战斗结束的时间

        public bool CreateBattleUnit(BattleUnitData battleUnitData, long actionTime)
        {
            var pos = LogicMap.Cells[battleUnitData.X, battleUnitData.Y];

            if (!IsWalkable(pos))
            {
                return false;
            }

            var unit = BattleUnit.NewBattleUnit(this, battleUnitData);
            AddUnit(unit, actionTime);
            return true;
        }

        public void RecallHero(BattleUnitUuid unitUuid, long actionTime)
        {
            if (unitUuid.Type != BattleUnitType.Hero)
            {
                LogAdapter.Error($"RecallHero failed, unitUuid: {unitUuid} is not HeroUnit");
                return;
            }

            var unit = GetUnit(unitUuid);
            if (unit == null) return;

            if (unit is Hero hero)
            {
                hero.BeforeRecall(actionTime);
                hero.Recall(actionTime);
            }
        }

        public void RemoveBattleUnit(BattleUnitUuid unitUuid, long actionTime)
        {
            var unit = GetUnit(unitUuid);
            if (unit != null)
            {
                unit.BeforeRemovedFromBattleMap(actionTime);
                Units.Remove(unit);
            }
        }

        /// <summary>
        /// 设置或取消英雄的高优先级攻击目标
        /// </summary>
        public void SetHighPriorityUnit(BattleUnitUuid unitUuid, bool isHighPriority)
        {
            if (!isHighPriority)
            {
                HighPriorityUnits.RemoveAll(unit => unit.Uuid.Equals(unitUuid));
                return;
            }

            var unit = GetUnit(unitUuid);
            if (unit == null || HighPriorityUnits.Contains(unit)) return;
            HighPriorityUnits.Add(unit);
        }

        public void AddBonusToAllMonsters(Bonus bonus, long actionTime)
        {
            MonsterExtraBonus.Add(bonus);

            try
            {
                IsMonsterExtraBonusEffecting = true;
                
                foreach (var unit in Units)
                {
                    if (unit.Uuid.Type != BattleUnitType.Monster) continue;
                    unit.UpdateFinalAttribute(actionTime);
                }
            }
            finally
            {
                IsMonsterExtraBonusEffecting = false;
            }
        }
        
        // 设置战斗地图剩余时间
        public void SetBattleMapShowFinishedLeftTime(long leftTime, long actionTime)
        {
            if (ShowBattleMapFinishedTime != 0)
            {
                TaskScheduler.Cancel(new BattleMapShowFinishedTask() { MapId = Id }, ShowBattleMapFinishedTime);
            }

            if (leftTime == 0)
            {
                ShowBattleMapFinishedTime = 0;
            }
            else
            {
                ShowBattleMapFinishedTime = actionTime + leftTime;
                TaskScheduler.Schedule(new BattleMapShowFinishedTask() { MapId = Id }, ShowBattleMapFinishedTime);
            }
        }

        public void ResetRandomSeed()
        {
            RandUtil = RandUtilCreator.NewLCGRandomWithSafeNumberDefault(999);
        }

        /// <summary>
        /// 设置地图进入怪物来袭模式，这会修改怪物的索敌逻辑，同时限制英雄在一定范围内活动
        /// </summary>
        /// <param name="unitUuid">要守护的目标</param>
        /// <param name="defenseRadius">英雄活动半径，单位为逻辑格</param>
        /// <param name="targetFindingRadius">英雄以守护目标为圆心的索敌半径，单位为逻辑格</param>
        public void SetUpMonsterStrike(BattleUnitUuid unitUuid, int defenseRadius, int targetFindingRadius)
        {
            var unit = GetUnit(unitUuid);
            if (unit == null) return;
            DefenseTargetPos = unit.Pos;
            DefenseRadius = defenseRadius;
            TargetFindingRadius = targetFindingRadius;
            IsInMonsterStrike = true;
        }
    }
    
    public struct BattleMapShowFinishedTask : IScheduledTask, IEquatable<BattleMapShowFinishedTask>
    {
        public uint MapId;
        public void Execute(long expireTime)
        {
            var battleMap = BattleMap.GetBattleMap(MapId);
            if (battleMap == null) return;
            battleMap.ShowBattleMapFinishedTime = 0;
            battleMap.OutputBattleMapShowFinish();
        }

        public bool Equals(BattleMapShowFinishedTask other)
        {
            return MapId == other.MapId;
        }

        public override bool Equals(object obj)
        {
            return obj is BattleMapShowFinishedTask other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (int)MapId;
        }
    }
}
