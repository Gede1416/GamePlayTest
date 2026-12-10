
namespace ZbBattleTest.Core
{
    public class HealBuff : Buff
    {
        public HealBuff(long uuid, EffectDefinition buffItem, long actionTime) : base(uuid, buffItem, actionTime)
        {
        }

        public override bool Action(long actionTime)
        {
            if (TargetUnit.HasBattleState(BattleState.NoHeal)) // 禁止治疗
            {
                return false;
            }

            var sourceUnit = TargetUnit.BattleMap.GetUnit(BuffCreator.CastSkillParams.SourceUnitUuid);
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