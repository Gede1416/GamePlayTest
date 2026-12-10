
namespace ZbBattleTest.Core
{
    public class NoHealBuff : Buff
    {
        public NoHealBuff(long uuid, EffectDefinition buffItem, long actionTime) : base(uuid, buffItem, actionTime)
        {
        }

        public override bool Action(long actionTime)
        {
            TargetUnit.AddBattleState(BattleState.NoHeal);
            return true;
        }

        public override void OnInvalid(long actionTime)
        {
            TargetUnit.RemoveBattleState(BattleState.NoHeal);
        }

        public override bool IsEffectiveImmediatelyBuff()
        {
            return true;
        }
    }
}