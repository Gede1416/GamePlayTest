using System;
using System.Collections.Generic;

namespace ZbBattleTest.Core
{
    public partial class BattleUnit
    {
        public readonly List<Skill> Skills = new();
        public long SkillCastEndTime { get; private set; } // 施法锁定结束的逻辑时间，单位毫秒
        public bool IsCastingSkill => SkillCastEndTime != 0; // 结束任务执行前持续阻止普攻

        public void CastPassiveSkill(long actionTime)
        {
            foreach (var skill in Skills)
            {
                if (skill.SkillItem.Type != (int)SkillType.Passive) continue;

                var castSkillParams = new CastSkillParams(Uuid, BattleUnitUuid.Empty, skill);
                CastSkill(castSkillParams, actionTime);
            }
        }

        public void CastActiveSkill(long actionTime)
        {
            foreach (var skill in Skills)
            {
                if (skill.SkillItem.Type != (int)SkillType.Active) continue;
                CastActiveSkill(skill, actionTime);
            }
        }

        public void CastActiveSkill(Skill skill, long actionTime)
        {
            if (State != BattleUnitState.None || Hp <= 0) return;

            skill.NextCastTime = actionTime + skill.SkillItem.Cd;
            ScheduleCastActiveSkill(skill);

            if (HasBattleState(ZbBattleTest.Core.BattleState.Confuse)) // 混乱状态无法释放主动技能
            {
                return;
            }

            BeginSkillCast(skill, actionTime);
            var castSkillParams = new CastSkillParams(Uuid, Target?.Uuid ?? BattleUnitUuid.Empty, skill);
            CastSkill(castSkillParams, actionTime);
        }

        /// <summary>按主动技能中最长的施法时长锁定普攻，重叠施法只延长结束时间。</summary>
        private void BeginSkillCast(Skill skill, long actionTime)
        {
            var castTime = 0;
            foreach (var basicId in skill.SkillItem.SkillsBasicList)
            {
                castTime = Math.Max(castTime, LocalBattleData.GetEffect((uint)basicId).SkillCastTime);
            }

            if (castTime == 0) return;

            var endTime = actionTime + castTime;
            if (endTime <= SkillCastEndTime) return;

            if (IsCastingSkill)
            {
                CancelSkillCast();
            }
            else
            {
                PauseBattleRound(actionTime);
            }

            SkillCastEndTime = endTime;
            BattleMap.TaskScheduler.Schedule(new FinishSkillCastTask
            {
                MapId = BattleMap.Id,
                UnitUuid = Uuid,
            }, SkillCastEndTime);
        }

        /// <summary>施法结束后恢复暂停的普攻；已失效的结束任务不能提前解锁。</summary>
        internal void FinishSkillCast(long actionTime)
        {
            if (!IsCastingSkill || SkillCastEndTime != actionTime) return;

            SkillCastEndTime = 0;
            if (State != BattleUnitState.None || Hp <= 0) return;

            ResumeBattleRound(actionTime);
        }

        /// <summary>取消施法结束任务，离场或召回时由回合清理负责丢弃暂停进度。</summary>
        public void CancelSkillCast()
        {
            if (!IsCastingSkill) return;

            BattleMap.TaskScheduler.Cancel(new FinishSkillCastTask
            {
                MapId = BattleMap.Id,
                UnitUuid = Uuid,
            }, SkillCastEndTime);
            SkillCastEndTime = 0;
        }

        public void ScheduleCastActiveSkill(Skill skill)
        {
            BattleMap.TaskScheduler.Schedule(new CastActiveSkillTask
            {
                MapId = BattleMap.Id,
                UnitUuid = Uuid,
                SkillId = skill.SkillItem.ID,
            }, skill.NextCastTime);
        }

        public void CancelCastActiveSkill(Skill skill)
        {
            BattleMap.TaskScheduler.Cancel(new CastActiveSkillTask
            {
                MapId = BattleMap.Id,
                UnitUuid = Uuid,
                SkillId = skill.SkillItem.ID,
            }, skill.NextCastTime);
        }

        private void CastChaseSkill(long actionTime)
        {
            foreach (var skill in Skills)
            {
                if (skill.SkillItem.Type != (int)SkillType.Chase) continue;
                if (skill.NextCastTime > actionTime) continue;

                skill.NextCastTime = actionTime + skill.SkillItem.Cd;

                var castSkillParams = new CastSkillParams(Uuid, Target.Uuid, skill);
                CastSkill(castSkillParams, actionTime);
            }
        }

        private void CastSkill(CastSkillParams @params, long actionTime)
        {
            if (HasBattleState(ZbBattleTest.Core.BattleState.Berserk))
            {
                @params.WithBerserk = true;
            }

            BattleMap.OutputBattleUnitCastSkill(this, @params.TargetUnitUuid, @params.Skill.SkillItem.ID, actionTime);

            var skillItem = @params.Skill.SkillItem;

            for (var i = 0; i < skillItem.SkillsBasicList.Count; i++)
            {
                var buffId = skillItem.SkillsBasicList[i];
                var buffItem = LocalBattleData.GetEffect((uint)buffId);
                if (buffItem == null) continue;

                if (buffItem.TakeEffectTime == (int)BuffCreateOccasionType.Immediately)
                {
                    AddBuffCreator(@params, buffItem, i, actionTime);
                }
            }

            TriggerBuffCreators(BuffCreatorTriggerType.CastSkill, new BuffTriggerContext { SkillType = @params.Skill.SkillItem.Type }, actionTime);
        }


        public void NormalAttack(long actionTime)
        {
            if (Target == null || IsCastingSkill || State != BattleUnitState.None || Hp <= 0) return;

            if (HasBattleState(ZbBattleTest.Core.BattleState.Disarm)) // 缴械状态无法进行普通攻击
            {
                return;
            }

            var normalAttackSkill = Skills.Find(s => s.SkillItem.Type == (int)SkillType.NormalAttack);
            if (normalAttackSkill == null) return;

            var times = 1;
            if (HasBattleState(ZbBattleTest.Core.BattleState.DoubleHit)) // 双击状态普通攻击次数翻倍
            {
                times = 2;
            }

            for (var i = 0; i < times; i++)
            {
                var castSkillParams = new CastSkillParams(Uuid, Target.Uuid, normalAttackSkill);
                CastSkill(castSkillParams, actionTime);
                CastChaseSkill(actionTime);
            }
        }
    }

    public class CastSkillParams
    {
        public readonly BattleUnitUuid SourceUnitUuid;
        public readonly BattleUnitUuid TargetUnitUuid;
        public readonly Skill Skill;
        public bool WithBerserk; // 是否暴走状态下释放技能

        public CastSkillParams(BattleUnitUuid sourceUnitUuid, BattleUnitUuid targetUnitUuid, Skill skill)
        {
            SourceUnitUuid = sourceUnitUuid;
            TargetUnitUuid = targetUnitUuid;
            Skill = skill;
        }
    }

    /// <summary>结束单位的施法锁定，并恢复普攻调度。</summary>
    public struct FinishSkillCastTask : IScheduledTask, IEquatable<FinishSkillCastTask>
    {
        public uint MapId; // 战斗地图编号
        public BattleUnitUuid UnitUuid; // 施法单位标识

        /// <summary>仅在单位仍存在时处理施法结束。</summary>
        public void Execute(long expireTime)
        {
            var battleMap = BattleMap.GetBattleMap(MapId);
            battleMap?.GetUnit(UnitUuid)?.FinishSkillCast(expireTime);
        }

        public bool Equals(FinishSkillCastTask other)
        {
            return MapId == other.MapId && UnitUuid.Equals(other.UnitUuid);
        }

        public override bool Equals(object obj)
        {
            return obj is FinishSkillCastTask other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(MapId, UnitUuid);
        }
    }

    public struct CastActiveSkillTask : IScheduledTask, IEquatable<CastActiveSkillTask>
    {
        public uint MapId;
        public BattleUnitUuid UnitUuid;
        public uint SkillId;

        public void Execute(long expireTime)
        {
            var battleMap = BattleMap.GetBattleMap(MapId);
            var battleUnit = battleMap?.GetUnit(UnitUuid);
            if (battleUnit == null) return;

            var skillId = SkillId;
            var skill = battleUnit.Skills.Find(s => s.SkillItem.ID == skillId);
            if (skill == null) return;
            battleUnit.CastActiveSkill(skill, expireTime);
        }

        public bool Equals(CastActiveSkillTask other)
        {
            return MapId == other.MapId && UnitUuid.Equals(other.UnitUuid) && SkillId == other.SkillId;
        }

        public override bool Equals(object obj)
        {
            return obj is CastActiveSkillTask other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(MapId, UnitUuid, SkillId);
        }
    }
}
