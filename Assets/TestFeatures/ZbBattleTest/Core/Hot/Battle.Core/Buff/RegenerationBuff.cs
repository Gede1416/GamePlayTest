
namespace ZbBattleTest.Core
{
    public class RegenerationBuff : Buff, IIntervalAction
    {
        public long NextActionTime { get; set; }

        public RegenerationBuff(long uuid, CastSkillParams castSkillParams, EffectDefinition buffItem, long actionTime) : base(uuid, buffItem, actionTime)
        {
            NextActionTime = actionTime + int.Parse(buffItem.GetBuffParam(castSkillParams.Skill, 1)) / 10;
        }

        public override bool Action(long actionTime)
        {
            NextActionTime = actionTime + int.Parse(BuffItem.GetBuffParam(BuffCreator.CastSkillParams.Skill, 1)) / 10;
            ScheduleNextActionTask();

            if (TargetUnit.HasBattleState(BattleState.NoHeal)) // 禁止治疗
            {
                return false;
            }

            var sourceUnit = TargetUnit.BattleMap.GetUnit(BuffCreator.CastSkillParams.SourceUnitUuid, true);
            if (sourceUnit == null) return false;


            var skillsMult = int.Parse(BuffItem.GetBuffParam(BuffCreator.CastSkillParams.Skill, 0));
            var heal = BattleUtil.CalHeal(sourceUnit, skillsMult, actionTime);
            BattleUtil.MakeHeal(sourceUnit, TargetUnit, heal, this, actionTime);
            return true;
        }

        public override void OnInvalid(long actionTime)
        {
        }

        public override bool IsEffectiveImmediatelyBuff()
        {
            return false;
        }
    }
}