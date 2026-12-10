using System.Collections.Generic;

namespace ZbBattleTest.Core
{
    public class ImmunityBuff : Buff
    {
        public ImmunityBuff(long uuid, EffectDefinition buffItem, long actionTime) : base(uuid, buffItem, actionTime)
        {
        }

        public override bool Action(long actionTime)
        {
            List<int> buffTypes = new();
            foreach (var typeStr in BuffItem.GetBuffParam(BuffCreator.CastSkillParams.Skill, 0).Split("|"))
            {
                if (int.TryParse(typeStr, out var type))
                {
                    buffTypes.Add(type);
                }
            }

            foreach (var buff in TargetUnit.Buffs)
            {
                if (!buff.IsValid)
                {
                    continue;
                }

                if (buffTypes.Contains(buff.BuffItem.SkillsBasicEffect))
                {
                    buff.Invalidate(actionTime);
                }
            }

            return true;
        }

        public override void OnInvalid(long actionTime)
        {
        }

        public override bool IsEffectiveImmediatelyBuff()
        {
            return true;
        }
    }
}