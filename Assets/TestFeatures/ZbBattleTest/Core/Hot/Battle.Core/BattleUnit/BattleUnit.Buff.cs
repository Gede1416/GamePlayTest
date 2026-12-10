using System.Collections.Generic;
using System.Linq;

namespace ZbBattleTest.Core
{
    public partial class BattleUnit
    {
        public readonly List<Buff> Buffs = new();

        public long BattleState;

        public void AddBuff(BuffCreator buffCreator, long actionTime)
        {
            if (State != BattleUnitState.None) return;

            var buff = Buff.NewBuff(buffCreator, this, BattleMap.NextBuffUuid, actionTime);

            if (buff.EndTime == 0)
            {
                buff.Action(actionTime);
                return;
            }

            var addBuff = AddBuff1(buff);
            if (addBuff == null) return;

            if (addBuff.Uuid == buff.Uuid)
            {
                Buffs.Add(buff);
                
                BattleMap.OutputAddBuff(Uuid, buff, actionTime);
                
                buff.ScheduleTask();

                if (buff.IsEffectiveImmediatelyBuff()) buff.Action(actionTime);
            }
            else
            {
                buff.OnOverLay(actionTime);
            }

            AddNextBuffCreator(buffCreator, actionTime);
        }

        private Buff AddBuff1(Buff buff)
        {
            if (IsImmuneBuff(buff))
            {
                return null;
            }

            var buffItem = buff.BuffItem;
            if (buffItem.SkillsBasicEffect == (int)BuffType.Immunity) // 免疫效果直接叠加
            {
                return buff;
            }

            if (buffItem.MaxLayers <= 1) // 不可叠加的
            {
                if (buffItem.SkillsBasicEffect == (int)BuffType.Bonus) return buff; // 属性类直接添加
                return TryGetBuffByType((BuffType)buffItem.SkillsBasicEffect) != null ? null : buff;
            }

            // 可叠加的

            var oldBuff = TryGetBuffById(buffItem.ID);
            if (buffItem.SkillsBasicEffect == (int)BuffType.Bonus)
            {
                if (oldBuff != null && oldBuff.BuffCreator.CastSkillParams.SourceUnitUuid.Equals(buff.BuffCreator.CastSkillParams.SourceUnitUuid)) // 同一来源的属性Buff叠加
                {
                    oldBuff.OverLay(buff);
                    return oldBuff;
                }

                return buff;
            }

            if (oldBuff == null) return buff; // 同一来源的属性Buff叠加

            if (oldBuff.BuffCreator.CastSkillParams.SourceUnitUuid.Equals(buff.BuffCreator.CastSkillParams.SourceUnitUuid))
            {
                oldBuff.OverLay(buff);
                return oldBuff;
            }

            return null;
        }

        public Buff TryGetBuffByType(BuffType buffType)
        {
            return Buffs.FirstOrDefault(buff => buff.BuffItem.SkillsBasicEffect == (int)buffType);
        }

        public Buff TryGetBuffById(uint buffId)
        {
            return Buffs.FirstOrDefault(buff => buff.BuffItem.ID == buffId);
        }

        public Buff GetBuff(long uuid)
        {
            return Buffs.FirstOrDefault(buff => buff.Uuid == uuid);
        }

        public BuffCreator GetBuffCreator(long uuid)
        {
            return BuffCreators.FirstOrDefault(buffCreator => buffCreator.Uuid == uuid);
        }

        public void AddBattleState(BattleState state)
        {
            BattleState |= (long)state;
        }

        public void RemoveBattleState(BattleState state)
        {
            BattleState &= ~(long)state;
        }

        public bool HasBattleState(BattleState state)
        {
            return (BattleState & (long)state) != 0;
        }

        public void RemoveInvalidBuffs(long actionTime)
        {
            for (var i = Buffs.Count - 1; i >= 0; i--)
            {
                var buff = Buffs[i];
                if (!buff.IsValid)
                {
                    Buffs.RemoveAt(i);
                }
            }
        }

        public void RemoveInvalidBuffCreators(long actionTime)
        {
            for (var i = BuffCreators.Count - 1; i >= 0; i--)
            {
                var buffCreator = BuffCreators[i];
                if (!buffCreator.IsValid)
                {
                    BuffCreators.RemoveAt(i);
                }
            }
        }

        public bool IsImmuneBuff(Buff newBuff)
        {
            foreach (var buff in Buffs)
            {
                if (!buff.IsValid || buff.BuffItem.SkillsBasicEffect != (int)BuffType.Immunity)
                {
                    continue;
                }

                var buffTypeListStr = buff.BuffItem.GetBuffParam(buff.BuffCreator.CastSkillParams.Skill, 0);
                var buffTypeList = buffTypeListStr.Split('|').Select(uint.Parse).ToList();
                foreach (var immuneBuffType in buffTypeList)
                {
                    if ((uint)newBuff.BuffItem.SkillsBasicEffect == immuneBuffType)
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}