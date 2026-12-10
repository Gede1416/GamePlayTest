
namespace ZbBattleTest.Core
{
    /**
     * 暴走：BUFF，生效期间不分敌我，攻击最近目标。
     */
    public class BerserkBuff : Buff
    {
        public BerserkBuff(long uuid, EffectDefinition buffItem, long actionTime) : base(uuid, buffItem, actionTime)
        {
        }

        public override bool Action(long actionTime)
        {
            TargetUnit.AddBattleState(BattleState.Berserk);
            return true;
        }

        public override void OnInvalid(long actionTime)
        {
            TargetUnit.RemoveBattleState(BattleState.Berserk);
        }

        public override bool IsEffectiveImmediatelyBuff()
        {
            return true;
        }
    }
}