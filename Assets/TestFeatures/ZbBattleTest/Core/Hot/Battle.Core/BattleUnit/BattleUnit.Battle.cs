using System.Collections.Generic;
using System.Numerics;
using ZbBattleTest.Core;

namespace ZbBattleTest.Core
{
    public partial class BattleUnit
    {
        public BattleUnit Target = null;
        private BattleUnit moveAttackTarget; // 当前移动正在追击的目标，停止移动后清除
        private int minMoveAttackDistance = int.MaxValue; // 本次追击路径内与目标的最小格子距离
        public readonly List<BattleUnit> AttackingMeUnits = new();

        public readonly List<BattleUnitUuid> AttackerUuidList = new();

        public int AttackRange => (int)FinalAttribute.GetValue(AttributeId.AttackDistance) / 10;

        public void SetTarget(BattleUnit newTarget, long actionTime)
        {
            if (BattleMap.IsInMonsterStrike && !CanAttackUnit(newTarget)) return;

            // 存在有效悬赏目标时，英雄不能被范围内普通怪抢占目标
            if (this is Hero &&
                !BattleMap.HighPriorityUnits.Contains(newTarget) &&
                GetHighPriorityEnemyUnit() != null)
            {
                return;
            }

            // 施法期间换目标时，旧目标的暂停普攻不能在解锁后继续出手。
            if (Target != newTarget && Round.IsPaused)
            {
                CleanBattleRound(actionTime);
            }

            if (Target != null)
            {
                Target.RemoveAttackingMeUnit(this);
            }

            Target = newTarget;

            newTarget.AddAttackingMeUnit(this);

            BattleMap.OutputBattleUnitTargetChange(this, actionTime);

            if (CanBeginRound())
            {
                BeginRound(actionTime);
            }
        }

        public void ClearTarget(long actionTime)
        {
            if (Target == null)
            {
                LogAdapter.Error($"BattleUnit.ClearTarget Target == null, unitUuid: {Uuid}");
                return;
            }

            Target.RemoveAttackingMeUnit(this);

            Target = null;

            if (Round.IsPaused) CleanBattleRound(actionTime);

            BattleMap.OutputBattleUnitTargetChange(this, actionTime);
        }

        public void AddAttackerUnitUuid(BattleUnitUuid attackerUuid)
        {
            if (!AttackerUuidList.Contains(attackerUuid))
            {
                AttackerUuidList.Add(attackerUuid);
            }
        }

        public void AddAttackingMeUnit(BattleUnit unit)
        {
            if (!AttackingMeUnits.Contains(unit))
            {
                AttackingMeUnits.Add(unit);
            }
            else
            {
                // TODO(ZL): log error
            }
        }

        public void RemoveAttackingMeUnit(BattleUnit unit)
        {
            if (AttackingMeUnits.Contains(unit))
            {
                AttackingMeUnits.Remove(unit);
            }
            else
            {
                // TODO(ZL): log error
            }
        }

        public void SearchTarget(long actionTime)
        {
            if (IsMonsterStrikeAttacker)
            {
                var target = GetMonsterStrikeTarget();
                if (target != null && CanAttackUnit(target)) SetTarget(target, actionTime);
                return;
            }

            if (this is Hero)
            {
                foreach (var highPriorityUnit in BattleMap.HighPriorityUnits)
                {
                    if (!BattleMap.Units.Contains(highPriorityUnit)) continue;
                    if (CanAttackUnit(highPriorityUnit))
                    {
                        SetTarget(highPriorityUnit, actionTime);
                        return;
                    }
                }
            }

            foreach (var unit in BattleMap.Units)
            {
                if (CanAttackUnit(unit))
                {
                    SetTarget(unit, actionTime);
                    return;
                }
            }
        }

        /// <summary>守护期间取消越界追击，并在英雄重返视野后让怪物从法阵切回英雄。</summary>
        internal void RefreshMonsterStrikeTarget(long actionTime)
        {
            if (!BattleMap.IsInMonsterStrike || State != BattleUnitState.None) return;

            var currentTarget = Target ?? moveAttackTarget; // 攻击目标优先，否则取正在追击的移动目标
            // 目标已离场，或已不能作为合法敌人（失效、友军、英雄在索敌圆外）
            bool resetTarget = currentTarget != null &&
                               (!BattleMap.Units.Contains(currentTarget) || !CanFindEnemyUnit(currentTarget));
            // 战斗中的英雄正从守护圆内向外走，取消这次移动
            bool resetMove = IsMoving &&
                             !BattleMap.CanMoveWithinDefenseArea(this, Pos, MoveData.Target);

            // 下一步仍在圆内，但路径终点已出守护区域，同样取消移动
            if (IsMoving && BattleMap.HasHeroDefenseLimit(this))
            {
                var endPos = MoveData.NextPath.Count > 0 ? MoveData.NextPath[MoveData.NextPath.Count - 1] : MoveData.Target;
                resetMove |= !BattleMap.IsInsideDefenseArea(endPos);
            }

            // 来袭怪物优先追视野内英雄，没有英雄时才打守护目标
            if (IsMonsterStrikeAttacker)
            {
                var preferredTarget = GetMonsterStrikeTarget();
                if (currentTarget != null)
                {
                    // 当前追击的英雄已超出自身视野
                    bool heroOutOfSight = currentTarget.Uuid.Type == BattleUnitType.Hero && this is Monster monster &&
                        BattleMap.GetDistance(Pos, GetClosestOccupiedCell(currentTarget)) > monster.Sight;
                    // 英雄出视野，或正在打守护目标但视野内已出现英雄，都重新索敌
                    resetTarget |= heroOutOfSight ||
                        (currentTarget.Uuid.Type == BattleUnitType.DefenseTarget && preferredTarget?.Uuid.Type == BattleUnitType.Hero);
                }
                else if (IsMoving && MoveData.MoveAction == MoveAction.Patrol && preferredTarget != null)
                {
                    resetMove = true; // 巡逻中发现可攻击目标，打断巡逻
                }
            }

            if (!resetTarget && !resetMove) return;

            // 同时取消旧攻击回合和移动任务，避免重新索敌后仍执行旧目标的攻击。
            if (Target != null) ClearTarget(actionTime);
            CleanBattleRound(actionTime);
            moveAttackTarget = null;
            minMoveAttackDistance = int.MaxValue;
            // 移动中由 StopMove 内部重新索敌；静止单位直接索敌
            if (IsMoving) StopMove(actionTime);
            else SearchTarget(actionTime);
            NextMoveTime = 0; // 清除移动冷却，允许立刻开始下一次移动
        }

        public abstract void OnDead(long actionTime);


        public void BeforeRemovedFromBattleMap(long actionTime)
        {
            State = BattleUnitState.Removing;
            CancelSkillCast();
            BattleMap.HighPriorityUnits.Remove(this);

            foreach (var skill in Skills)
            {
                if (skill.SkillItem.Type == (int)SkillType.Active && skill.NextCastTime != 0)
                {
                    CancelCastActiveSkill(skill);
                }
            }

            foreach (var buffCreator in BuffCreators)
            {
                if (buffCreator.IsValid == false) continue;
                buffCreator.Invalidate(actionTime);
            }

            foreach (var buff in Buffs)
            {
                if (buff.IsValid == false) continue;
                buff.Invalidate(actionTime);
            }

            if (Target != null)
            {
                ClearTarget(actionTime);
            }

            for (var i = AttackingMeUnits.Count - 1; i >= 0; i--)
            {
                var unit = AttackingMeUnits[i];
                unit.ClearTarget(actionTime);
                unit.SearchTarget(actionTime);
            }

            CleanBattleRound(actionTime);


            if (IsMoving)
            {
                CancelMoveTask();
                StopMove(actionTime);
            }

            BattleMap.DecUnitOccupiedTimes(this, Pos);
        }
    }
}
