
namespace ZbBattleTest.Core
{
    public class DamageBuff : Buff
    {
        public DamageBuff(long uuid, EffectDefinition buffItem, long actionTime) : base(uuid, buffItem, actionTime)
        {
        }

        public override bool Action(long actionTime)
        {
            var sourceUnit = TargetUnit.BattleMap.GetUnit(BuffCreator.CastSkillParams.SourceUnitUuid);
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