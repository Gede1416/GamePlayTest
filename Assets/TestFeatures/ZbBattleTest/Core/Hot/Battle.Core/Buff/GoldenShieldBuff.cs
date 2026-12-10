
namespace ZbBattleTest.Core
{
    public class GoldenShieldBuff : Buff
    {
        public GoldenShieldBuff(long uuid, EffectDefinition buffItem, long actionTime) : base(uuid, buffItem, actionTime)
        {
        }

        public override bool Action(long actionTime)
        {
            return false;
        }

        public override void OnInvalid(long actionTime)
        {
        }

        public override bool IsEffectiveImmediatelyBuff()
        {
            return true;
        }

        public override void OnOverLay(long actionTime)
        {
            // 可在此实现叠加行为（例如刷新层数、提示等）
        }
    }
}