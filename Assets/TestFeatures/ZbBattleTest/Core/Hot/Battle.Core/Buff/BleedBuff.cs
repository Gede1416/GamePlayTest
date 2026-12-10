
namespace ZbBattleTest.Core
{
    public class BleedBuff : Buff, IIntervalAction
    {
        public long NextActionTime { get; set; }

        public BleedBuff(long uuid, CastSkillParams castSkillParams, EffectDefinition buffItem, long actionTime) : base(uuid, buffItem, actionTime)
        {
            NextActionTime = actionTime + int.Parse(buffItem.GetBuffParam(castSkillParams.Skill, 1)) / 10;
        }

        public override bool Action(long actionTime)
        {
            NextActionTime = actionTime + int.Parse(BuffItem.GetBuffParam(BuffCreator.CastSkillParams.Skill, 1)) / 10;
            ScheduleNextActionTask();

            var sourceUnit = TargetUnit.BattleMap.GetUnit(BuffCreator.CastSkillParams.SourceUnitUuid, true);
            if (sourceUnit == null) return false;


            var skillsMult = int.Parse(BuffItem.GetBuffParam(BuffCreator.CastSkillParams.Skill, 0));
            var damage = BattleUtil.CalDamage(sourceUnit, TargetUnit, this, skillsMult, actionTime);
            BattleUtil.MakeDamage(sourceUnit, TargetUnit, damage, this, actionTime);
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