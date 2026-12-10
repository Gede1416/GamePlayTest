
namespace ZbBattleTest.Core
{
    public class DisarmBuff : Buff
    {
        public DisarmBuff(long uuid, EffectDefinition buffItem, long actionTime) : base(uuid, buffItem, actionTime)
        {
        }

        public override bool Action(long actionTime)
        {
            TargetUnit.AddBattleState(BattleState.Disarm);
            return true;
        }

        public override void OnInvalid(long actionTime)
        {
            TargetUnit.RemoveBattleState(BattleState.Disarm);
        }

        public override bool IsEffectiveImmediatelyBuff()
        {
            return true;
        }
    }
}