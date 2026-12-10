using System.Numerics;

namespace ZbBattleTest.Core
{
    public class BonusBuff : Buff
    {
        public Bonus Bonus;

        public BonusBuff(long uuid, CastSkillParams castSkillParams, EffectDefinition buffItem, long actionTime) : base(uuid, buffItem, actionTime)
        {
            Bonus = new Bonus();
            var bonusId = (BonusId)int.Parse(buffItem.GetBuffParam(castSkillParams.Skill, 0));
            var bonusValue = BigInteger.Parse(buffItem.GetBuffParam(castSkillParams.Skill, 1));
            Bonus.SetValue(bonusId, bonusValue);
        }

        public override bool Action(long actionTime)
        {
            TargetUnit.UpdateFinalAttribute(actionTime);
            return true;
        }

        public override void OnInvalid(long actionTime)
        {
            TargetUnit.UpdateFinalAttribute(actionTime);
        }

        public override bool IsEffectiveImmediatelyBuff()
        {
            return true;
        }

        public override void OnOverLay(long actionTime)
        {
            TargetUnit.UpdateFinalAttribute(actionTime);
        }
    }
}