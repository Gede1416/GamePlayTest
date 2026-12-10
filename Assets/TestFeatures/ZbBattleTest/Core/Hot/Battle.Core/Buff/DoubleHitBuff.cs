
namespace ZbBattleTest.Core
{
    public class DoubleHitBuff : Buff
    {
        public DoubleHitBuff(long uuid, EffectDefinition buffItem, long actionTime) : base(uuid, buffItem, actionTime)
        {
        }

        public override bool Action(long actionTime)
        {
            TargetUnit.AddBattleState(BattleState.DoubleHit);
            return true;
        }

        public override void OnInvalid(long actionTime)
        {
            TargetUnit.RemoveBattleState(BattleState.DoubleHit);
        }

        public override bool IsEffectiveImmediatelyBuff()
        {
            return true;
        }
    }
}