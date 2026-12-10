namespace ZbBattleTest.Core
{
    public class Hero : BattleUnit
    {
        public Hero(BattleMap battleMap, BattleUnitData data) : base(battleMap, data)
        {
        }

        public override void OnDead(long actionTime)
        {
            // if (BattleMap.BattleMapType == BattleMapType.Jungle)
            // {
            //     BeforeRecall(actionTime);
            //     return;
            // }

            BeforeRemovedFromBattleMap(actionTime);
            BattleMap.Units.Remove(this);
            BattleMap.OutputBattleUnitDead(this, actionTime);
            BattleMap.CheckBattleMapFinished();
        }

        public override void NextMove(long actionTime)
        {
            if (State == BattleUnitState.Recalling)
            {
                Recall(actionTime);
                return;
            }

            // 开启守护时可能仍在圈外，先返回圆内可通行的格子，再恢复索敌。
            if (BattleMap.HasHeroDefenseLimit(this) && !BattleMap.IsInsideDefenseArea(Pos))
            {
                Move(BattleMap.DefenseTargetPos,
                    BattleMap.GetPendingTargetPosList(BattleMap.DefenseTargetPos, BattleMap.DefenseRadius, this),
                    MoveAction.MoveToTargetPos, actionTime);
                return;
            }

            var highPriorityUnit = GetHighPriorityEnemyUnit();
            if (highPriorityUnit != null)
            {
                MoveToAttackEnemy(highPriorityUnit, actionTime);
                return;
            }

            MoveToAttackClosestEnemy(actionTime);
        }

        public void Recall(long actionTime)
        {
            Move(BattleMap.EntranceList[0], BattleMap.EntranceList, MoveAction.Recall, actionTime);
        }


        public void BeforeRecall(long actionTime)
        {
            State = BattleUnitState.Recalling;
            CancelSkillCast();

            foreach (var buffCreator in BuffCreators)
            {
                if (!buffCreator.IsValid) continue;
                buffCreator.Invalidate(actionTime);
            }

            foreach (var buff in Buffs)
            {
                if (!buff.IsValid) continue;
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
        }
    }
}
