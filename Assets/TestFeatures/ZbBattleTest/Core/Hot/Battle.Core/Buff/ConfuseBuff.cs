
namespace ZbBattleTest.Core
{
    public class ConfuseBuff : Buff
    {
        public ConfuseBuff(long uuid, EffectDefinition buffItem, long actionTime) : base(uuid, buffItem, actionTime)
        {
        }

        public override bool Action(long actionTime)
        {
            TargetUnit.AddBattleState(BattleState.Confuse);
            return true;
        }

        public override void OnInvalid(long actionTime)
        {
            TargetUnit.RemoveBattleState(BattleState.Confuse);
        }

        public override bool IsEffectiveImmediatelyBuff()
        {
            return true;
        }
    }
}