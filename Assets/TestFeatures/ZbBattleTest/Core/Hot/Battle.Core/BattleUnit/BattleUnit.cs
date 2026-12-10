using System.Collections.Generic;
using System.Numerics;

namespace ZbBattleTest.Core
{
    /**
     * 地图里的单位，英雄，野怪，boss
     */
    public abstract partial class BattleUnit
    {
        public BattleUnitUuid Uuid { get; }

        public Career Career;

        public BigInteger Hp;
        public List<BattleUnitCellOffset> OccupiedCellOffsetList; // 最外圈占格相对于中心点的偏移

        public override bool Equals(object obj)
        {
            if (obj is not BattleUnit other) return false;
            return Uuid.Equals(other.Uuid);
        }

        public override int GetHashCode()
        {
            return Uuid.GetHashCode();
        }

        public void IncHp(BigInteger healAmount, long actionTime, HpChangeArgs args = default)
        {
            var missingHp = FinalAttribute.GetValue(AttributeId.MaxHp) - Hp;
            if (healAmount > missingHp)
            {
                healAmount = missingHp;
            }

            if (healAmount <= 0)
            {
                return;
            }

            Hp += healAmount;

            BattleMap.OutputBattleUnitHpChange(this, actionTime, default);
        }

        public BigInteger DecHp(BigInteger damageAmount, long actionTime, HpChangeArgs args = default)
        {
            if (damageAmount > Hp)
            {
                damageAmount = Hp;
            }

            if (damageAmount <= 0)
            {
                return 0;
            }

            Hp -= damageAmount;

            BattleMap.OutputBattleUnitHpChange(this, actionTime, args);

            return damageAmount;
        }

        public BattleUnit(BattleMap battleMap, BattleUnitData data)
        {
            Uuid = data.Uuid;
            Career = (Career)data.Career;
            Hp = data.Hp;
            OccupiedCellOffsetList = data.OccupiedCellOffsetList ?? new List<BattleUnitCellOffset>();

            BattleMap = battleMap;
            Pos = battleMap.LogicMap.Cells[data.X, data.Y];

            // 法阵等被动守护单位没有普攻技能，不创建无效技能。
            if (data.NormalAttackSkillId != 0)
                Skills.Add(new Skill(data.NormalAttackSkillId, 1));

            for (var i = 0; i < data.SkillIdList.Count; i++)
            {
                Skills.Add(new Skill(data.SkillIdList[i], (int)data.SkillLevelList[i]));
            }

            foreach (var item in data.BaseAttributeMap)
            {
                BaseAttribute.SetValue((AttributeId)item.Key, item.Value);
            }

            foreach (var item in data.BaseBonusMap)
            {
                BaseBonus.SetValue((BonusId)item.Key, item.Value);
            }

            FinalAttribute = new Attribute().Add(BaseAttribute).ApplyBonus(new Bonus().Add(BaseBonus));
            ApplyMonsterStrikeHeroBonuses();
        }

        public static BattleUnit NewBattleUnit(BattleMap battleMap, BattleUnitData data)
        {
            switch (data.Uuid.Type)
            {
                case BattleUnitType.Hero:
                    return new Hero(battleMap, data);
                case BattleUnitType.Monster:
                    return new Monster(battleMap, data);
                case BattleUnitType.Boss:
                    return new Boss(battleMap, data);
                default:
                    LogAdapter.Error($"[NewBattleUnit] invalid battleUnitType:{data.Uuid.Type}");
                    return null;
            }
        }
    }
}
