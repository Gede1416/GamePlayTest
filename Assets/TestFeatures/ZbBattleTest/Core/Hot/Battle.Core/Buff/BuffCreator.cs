using System;
using System.Collections.Generic;
using System.Numerics;

namespace ZbBattleTest.Core
{
    public partial class BuffCreator
    {
        public long Uuid;

        public bool IsValid; // Buff是否有效

        public long EndTime; // Buff结束时间点

        public BattleMap BattleMap;

        public EffectDefinition BuffItem; // 配置

        public BuffCreatorTriggerType TriggerType; // 触发类型

        public int BuffIndex; // 同一个技能中的第几个Buff, 用于触发后面的Buff

        public CastSkillParams CastSkillParams; // 释放技能时的参数

        public void OnInvalid(long actionTime)
        {
        }

        public void OnTrigger(BuffTriggerContext ctx, long actionTime)
        {
            switch (TriggerType)
            {
                case BuffCreatorTriggerType.Decided:
                    IsValid = false;
                    OnInvalid(actionTime);

                    SelectTargetAndAddBuff(ctx, actionTime);
                    break;
                case BuffCreatorTriggerType.Probability:
                    IsValid = false;
                    OnInvalid(actionTime);

                    var probability = int.Parse(BuffItem.GetBuffCreatorTriggerParam(CastSkillParams.Skill, 1));
                    if (BattleMap.RandUtil.RandomInt(0, 1000) + 1 < probability)
                    {
                        SelectTargetAndAddBuff(ctx, actionTime);
                    }

                    break;
                case BuffCreatorTriggerType.CastSkill:
                    probability = int.Parse(BuffItem.GetBuffCreatorTriggerParam(CastSkillParams.Skill, 1));
                    if (BattleMap.RandUtil.RandomInt(0, 1000) + 1 > probability)
                    {
                        break;
                    }

                    var skillType = int.Parse(BuffItem.GetBuffCreatorTriggerParam(CastSkillParams.Skill, 2));

                    if (skillType != (int)SkillType.All && ctx.SkillType != skillType)
                    {
                        break;
                    }

                    SelectTargetAndAddBuff(ctx, actionTime);
                    break;
                case BuffCreatorTriggerType.TakeDamage:
                    probability = int.Parse(BuffItem.GetBuffCreatorTriggerParam(CastSkillParams.Skill, 1));
                    if (BattleMap.RandUtil.RandomInt(0, 1000) + 1 > probability)
                    {
                        break;
                    }

                    skillType = int.Parse(BuffItem.GetBuffCreatorTriggerParam(CastSkillParams.Skill, 2));

                    if (skillType != (int)SkillType.All && ctx.SkillType != skillType)
                    {
                        break;
                    }

                    SelectTargetAndAddBuff(ctx, actionTime);
                    break;
                case BuffCreatorTriggerType.MakeDamage:
                    probability = int.Parse(BuffItem.GetBuffCreatorTriggerParam(CastSkillParams.Skill, 1));
                    if (BattleMap.RandUtil.RandomInt(0, 1000) + 1 > probability)
                    {
                        break;
                    }

                    skillType = int.Parse(BuffItem.GetBuffCreatorTriggerParam(CastSkillParams.Skill, 2));

                    if (skillType != (int)SkillType.All && ctx.SkillType != skillType)
                    {
                        break;
                    }

                    SelectTargetAndAddBuff(ctx, actionTime);
                    break;
                case BuffCreatorTriggerType.TakeHeal:
                    probability = int.Parse(BuffItem.GetBuffCreatorTriggerParam(CastSkillParams.Skill, 1));
                    if (BattleMap.RandUtil.RandomInt(0, 1000) + 1 > probability)
                    {
                        break;
                    }

                    skillType = int.Parse(BuffItem.GetBuffCreatorTriggerParam(CastSkillParams.Skill, 2));

                    if (skillType != (int)SkillType.All && ctx.SkillType != skillType)
                    {
                        break;
                    }

                    SelectTargetAndAddBuff(ctx, actionTime);
                    break;
            }
        }

        /// <summary>
        /// 为本次触发选择目标并添加效果，处理完成后归还目标列表。
        /// </summary>
        public void SelectTargetAndAddBuff(BuffTriggerContext ctx, long actionTime)
        {
            var sourceUnit = BattleMap.GetUnit(CastSkillParams.SourceUnitUuid);

            sourceUnit.BattleMap.OutputTriggerBuffCreator(sourceUnit.Uuid, BuffItem.ID, actionTime);

            var targets = SelectTargets(ctx, actionTime);

            foreach (var target in targets)
            {
                var flyingTime = BattleMap.GetDistance(sourceUnit.Pos, target.Pos) * LocalBattleData.ProjectileMsPerCell;
                BattleMap.OutputPlayBuffEffect(CastSkillParams.SourceUnitUuid, target.Uuid, BuffItem.ID, flyingTime, actionTime);
                if (BuffItem.TakeEffectTime != (int)BuffCreateOccasionType.Immediately)
                {
                    target.AddBuff(this, actionTime);
                }
                else
                {
                    BattleMap.AddFlyingBuff(this, target, actionTime + flyingTime);
                }
            }

            ListPool<BattleUnit>.Release(targets);
        }

        /// <summary>
        /// 优先使用事件目标，后续事件未指定目标时使用当前攻击目标。
        /// </summary>
        public List<BattleUnit> SelectTargets(BuffTriggerContext ctx, long actionTime)
        {
            var sourceUnit = BattleMap.GetUnit(CastSkillParams.SourceUnitUuid);

            List<BattleUnit> targets;

            if (CastSkillParams.WithBerserk)
            {
                targets = ListPool<BattleUnit>.Get();
                var target = sourceUnit.GetClosestEnemyUnitInAttackRange();
                if (target != null)
                {
                    targets.Add(target);
                }

                return targets;
            }

            var battleMap = sourceUnit.BattleMap;
            var pos = sourceUnit.Pos;
            var range = BuffItem.Range / 10;

            var targetType = BuffItem.Target;
            var targetUnitUuid = ctx.TargetUnitUuid;
            if (targetUnitUuid.Equals(BattleUnitUuid.Empty))
            {
                // 即时效果保留施放时的目标，后续事件不能复用创建时缓存的旧目标。
                targetUnitUuid = TriggerType is BuffCreatorTriggerType.Decided or BuffCreatorTriggerType.Probability
                    ? CastSkillParams.TargetUnitUuid
                    : sourceUnit.Target?.Uuid ?? BattleUnitUuid.Empty;
            }
            targets = battleMap.GetUnitsInRange(pos, range, sourceUnit, targetType, targetUnitUuid);

            var targetNum = BuffItem.TargetNum;

            if (targets.Count > targetNum)
            {
                BattleMap.RandUtil.Shuffle(targets);
                targets.RemoveRange(targetNum, targets.Count - targetNum);
            }

            return targets;
        }

        public List<int> GetNextBuffIndexList()
        {
            var nextBuffIndexList = new List<int>();
            var skillItem = CastSkillParams.Skill.SkillItem;

            if (BuffIndex == 0)
            {
                for (var i = 0; i < skillItem.SkillsBasicList.Count; i++)
                {
                    var buffItem = LocalBattleData.GetEffect((uint)skillItem.SkillsBasicList[i]);
                    if (buffItem == null) continue;
                    if (buffItem.TakeEffectTime == (int)BuffCreateOccasionType.AfterFirstBuff)
                    {
                        nextBuffIndexList.Add(i);
                    }
                }
            }

            if (BuffIndex == skillItem.SkillsBasicList.Count - 1) return nextBuffIndexList;

            {
                var buffItem = LocalBattleData.GetEffect((uint)skillItem.SkillsBasicList[BuffIndex + 1]);
                if (buffItem is { TakeEffectTime: (int)BuffCreateOccasionType.AfterLastBuff })
                {
                    nextBuffIndexList.Add(BuffIndex + 1);
                }
            }

            return nextBuffIndexList;
        }

        public void ScheduleInvalidTask()
        {
            if (EndTime <= 0) return;

            var task = new BuffCreatorInvalidTask
            {
                MapId = BattleMap.Id,
                UnitUuid = CastSkillParams.SourceUnitUuid,
                BuffCreatorUuid = Uuid
            };
            BattleMap.TaskScheduler.Schedule(task, EndTime);
        }

        public void CancelInvalidTask()
        {
            if (EndTime <= 0) return;

            var task = new BuffCreatorInvalidTask
            {
                MapId = BattleMap.Id,
                UnitUuid = CastSkillParams.SourceUnitUuid,
                BuffCreatorUuid = Uuid
            };
            BattleMap.TaskScheduler.Cancel(task, EndTime);
        }

        public void Invalidate(long actionTime)
        {
            if (EndTime > 0)
            {
                CancelInvalidTask();
            }

            Invalidate1(actionTime);
        }

        public void Invalidate1(long actionTime)
        {
            IsValid = false;
            OnInvalid(actionTime);
        }
    }

    /// <summary>
    /// Buff触发上下文
    /// </summary>
    public class BuffTriggerContext
    {
        public int SkillType;
        public BattleUnitUuid TargetUnitUuid; // 本次触发对应的目标单位
    }

    public struct BuffCreatorInvalidTask : IScheduledTask, IEquatable<BuffCreatorInvalidTask>
    {
        public uint MapId;
        public BattleUnitUuid UnitUuid;
        public long BuffCreatorUuid;

        public void Execute(long expireTime)
        {
            var battleMap = BattleMap.GetBattleMap(MapId);
            var battleUnit = battleMap?.GetUnit(UnitUuid);
            var buffCreator = battleUnit?.GetBuffCreator(BuffCreatorUuid);
            buffCreator?.Invalidate(expireTime);
        }

        public bool Equals(BuffCreatorInvalidTask other)
        {
            return MapId == other.MapId && UnitUuid.Equals(other.UnitUuid) && BuffCreatorUuid == other.BuffCreatorUuid;
        }

        public override bool Equals(object obj)
        {
            return obj is BuffCreatorInvalidTask other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(MapId, UnitUuid, BuffCreatorUuid);
        }
    }
}
