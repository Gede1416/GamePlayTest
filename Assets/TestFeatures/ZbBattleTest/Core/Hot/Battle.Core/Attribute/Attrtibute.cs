using System;
using System.Numerics;

namespace ZbBattleTest.Core

{
    public class Attribute
    {
        private const int IdMin = (int)AttributeId.MaxHp; // 枚举值连续，用定长数组代替 Dictionary，消除哈希查找和装箱
        private const int IdCount = (int)AttributeId.AttackDistance - IdMin + 1;

        private readonly BigInteger[] _values = new BigInteger[IdCount]; // 默认值即 BigInteger.Zero

        public void AddValue(AttributeId attributeId, BigInteger value)
        {
            var index = (int)attributeId - IdMin;
            if (index < 0 || index >= IdCount)
            {
                LogAdapter.Error($"[Attribute] invalid AttributeId:{attributeId}");
                return;
            }

            _values[index] += value;
        }

        public BigInteger GetValue(AttributeId attributeId)
        {
            return _values[(int)attributeId - IdMin];
        }

        public void SetValue(AttributeId attributeId, BigInteger value)
        {
            var index = (int)attributeId - IdMin;
            if (index < 0 || index >= IdCount) // 外部数据（配置/协议）可能传入非法 id，越界时报错并忽略
            {
                LogAdapter.Error($"[Attribute] invalid AttributeId:{attributeId}");
                return;
            }

            _values[index] = value;
        }

        public void Clear()
        {
            Array.Clear(_values, 0, IdCount);
        }

        public Attribute Add(Attribute other)
        {
            for (var i = 0; i < IdCount; i++)
            {
                if (!other._values[i].IsZero)
                {
                    _values[i] += other._values[i];
                }
            }

            return this;
        }

        public BigInteger GetDamageRate(int skillType, bool isAttacker)
        {
            if (isAttacker)
            {
                var makeDamageRate = GetValue(AttributeId.AllMakeDamageRate);

                switch (skillType)
                {
                    case (int)SkillType.Active:
                        makeDamageRate += GetValue(AttributeId.MakeActiveSkillDamageRate);
                        break;
                    case (int)SkillType.Chase:
                        makeDamageRate += GetValue(AttributeId.MakeChaseSkillDamageRate);
                        break;
                    case (int)SkillType.NormalAttack:
                        makeDamageRate += GetValue(AttributeId.MakeNormalAttackDamageRate);
                        break;
                }

                return makeDamageRate;
            }

            var takeDamageRate = GetValue(AttributeId.AllTakeDamageRate);

            switch (skillType)
            {
                case (int)SkillType.Active:
                    takeDamageRate += GetValue(AttributeId.TakeActiveSkillDamageRate);
                    break;
                case (int)SkillType.Chase:
                    takeDamageRate += GetValue(AttributeId.TakeChaseSkillDamageRate);
                    break;
                case (int)SkillType.NormalAttack:
                    takeDamageRate += GetValue(AttributeId.TakeNormalAttackDamageRate);
                    break;
            }

            return takeDamageRate;
        }

        /// <param name="ensurePositive">仅计算值，不使用到战斗时，不需要确保部分属性值为正，此时传false</param>
        public Attribute ApplyBonus(Bonus bonus, bool ensurePositive = true)
        {
            // HP
            {
                var basic = GetValue(AttributeId.MaxHp);
                var baseRate = GetValue(AttributeId.MaxHpRate);
                var inc = bonus.GetValue(BonusId.IncMaxHp);
                var dec = bonus.GetValue(BonusId.DecMaxHp);
                var incPer = bonus.GetValue(BonusId.IncMaxHpRate);
                var decPer = bonus.GetValue(BonusId.DecMaxHpRate);

                var finalRate = baseRate + incPer - decPer; // 万分比
                var multiplier = BigInteger.Add(10000, finalRate);
                var value = (basic + inc - dec) * multiplier / 10000;
                value = ClampNonNegative(value);

                SetValue(AttributeId.MaxHp, value);
                SetValue(AttributeId.MaxHpRate, finalRate);
            }

            // Atk
            {
                var basic = GetValue(AttributeId.Atk);
                var baseRate = GetValue(AttributeId.AtkRate);
                var inc = bonus.GetValue(BonusId.IncAtk);
                var dec = bonus.GetValue(BonusId.DecAtk);
                var incPer = bonus.GetValue(BonusId.IncAtkRate);
                var decPer = bonus.GetValue(BonusId.DecAtkRate);

                var finalRate = baseRate + incPer - decPer;
                var multiplier = BigInteger.Add(10000, finalRate);
                var value = (basic + inc - dec) * multiplier / 10000;
                value = ensurePositive ? EnsurePositive(value) : ClampNonNegative(value);

                SetValue(AttributeId.Atk, value);
                SetValue(AttributeId.AtkRate, finalRate);
            }

            // Def
            {
                var basic = GetValue(AttributeId.Def);
                var baseRate = GetValue(AttributeId.DefRate);
                var inc = bonus.GetValue(BonusId.IncDef);
                var dec = bonus.GetValue(BonusId.DecDef);
                var incPer = bonus.GetValue(BonusId.IncDefRate);
                var decPer = bonus.GetValue(BonusId.DecDefRate);

                var finalRate = baseRate + incPer - decPer;
                var multiplier = BigInteger.Add(10000, finalRate);
                var value = (basic + inc - dec) * multiplier / 10000;
                value = ClampNonNegative(value);

                SetValue(AttributeId.Def, value);
                SetValue(AttributeId.DefRate, finalRate);
            }

            // BreakDef (破防)
            {
                var basic = GetValue(AttributeId.BreakDef);
                var baseRate = GetValue(AttributeId.BreakDefRate);
                var inc = bonus.GetValue(BonusId.IncBreakDef);
                var dec = bonus.GetValue(BonusId.DecBreakDef);
                var incPer = bonus.GetValue(BonusId.IncBreakDefRate);
                var decPer = bonus.GetValue(BonusId.DecBreakDefRate);

                var finalRate = baseRate + incPer - decPer;
                var multiplier = BigInteger.Add(10000, finalRate);
                var value = (basic + inc - dec) * multiplier / 10000;
                value = ClampNonNegative(value);

                SetValue(AttributeId.BreakDef, value);
                SetValue(AttributeId.BreakDefRate, finalRate);
            }

            // As (攻速)
            {
                var basic = GetValue(AttributeId.As);
                var baseRate = GetValue(AttributeId.AsRate);
                var inc = bonus.GetValue(BonusId.IncAs);
                var dec = bonus.GetValue(BonusId.DecAs);
                var incPer = bonus.GetValue(BonusId.IncAsRate);
                var decPer = bonus.GetValue(BonusId.DecAsRate);

                var finalRate = baseRate + incPer - decPer;
                var multiplier = BigInteger.Add(10000, finalRate);
                var value = (basic + inc - dec) * multiplier / 10000;
                value = ClampNonNegative(value);

                SetValue(AttributeId.As, value);
                SetValue(AttributeId.AsRate, finalRate);
            }

            // Ms (移速)
            {
                var basic = GetValue(AttributeId.Ms);
                var baseRate = GetValue(AttributeId.MsRate);
                var inc = bonus.GetValue(BonusId.IncMs);
                var dec = bonus.GetValue(BonusId.DecMs);
                var incPer = bonus.GetValue(BonusId.IncMsRate);
                var decPer = bonus.GetValue(BonusId.DecMsRate);

                var finalRate = baseRate + incPer - decPer;
                var multiplier = BigInteger.Add(10000, finalRate);
                var value = (basic + inc - dec) * multiplier / 10000;
                value = ClampNonNegative(value);

                SetValue(AttributeId.Ms, value);
                SetValue(AttributeId.MsRate, finalRate);
            }

            // Hit (命中)
            {
                var basic = GetValue(AttributeId.Hit);
                var baseRate = GetValue(AttributeId.HitRate);
                var inc = bonus.GetValue(BonusId.IncHit);
                var dec = bonus.GetValue(BonusId.DecHit);
                var incPer = bonus.GetValue(BonusId.IncHitRate);
                var decPer = bonus.GetValue(BonusId.DecHitRate);

                var finalRate = baseRate + incPer - decPer;
                var multiplier = BigInteger.Add(10000, finalRate);
                var value = (basic + inc - dec) * multiplier / 10000;
                value = ClampNonNegative(value);

                SetValue(AttributeId.Hit, value);
                SetValue(AttributeId.HitRate, finalRate);
            }

            // Dodge (闪避)
            {
                var basic = GetValue(AttributeId.Dodge);
                var baseRate = GetValue(AttributeId.DodgeRate);
                var inc = bonus.GetValue(BonusId.IncDodge);
                var dec = bonus.GetValue(BonusId.DecDodge);
                var incPer = bonus.GetValue(BonusId.IncDodgeRate);
                var decPer = bonus.GetValue(BonusId.DecDodgeRate);

                var finalRate = baseRate + incPer - decPer;
                var multiplier = BigInteger.Add(10000, finalRate);
                var value = (basic + inc - dec) * multiplier / 10000;
                value = ClampNonNegative(value);

                SetValue(AttributeId.Dodge, value);
                SetValue(AttributeId.DodgeRate, finalRate);
            }

            // Crit (暴击)
            {
                var basic = GetValue(AttributeId.Crit);
                var baseRate = GetValue(AttributeId.CritRate);
                var inc = bonus.GetValue(BonusId.IncCrit);
                var dec = bonus.GetValue(BonusId.DecCrit);
                var incPer = bonus.GetValue(BonusId.IncCritRate);
                var decPer = bonus.GetValue(BonusId.DecCritRate);

                var finalRate = baseRate + incPer - decPer;
                var multiplier = BigInteger.Add(10000, finalRate);
                var value = (basic + inc - dec) * multiplier / 10000;
                value = ClampNonNegative(value);

                SetValue(AttributeId.Crit, value);
                SetValue(AttributeId.CritRate, finalRate);
            }

            // CritDamage (暴击伤害: 直接万分比相加)
            {
                var basic = GetValue(AttributeId.CritDamage);
                var inc = bonus.GetValue(BonusId.IncCritDamageRate);
                var dec = bonus.GetValue(BonusId.DecCritDamageRate);
                var value = basic + inc - dec;
                value = ClampNonNegative(value);
                SetValue(AttributeId.CritDamage, value);
            }

            // ResCrit (抗暴)
            {
                var basic = GetValue(AttributeId.ResCrit);
                var baseRate = GetValue(AttributeId.ResCritRate);
                var inc = bonus.GetValue(BonusId.IncResCrit);
                var dec = bonus.GetValue(BonusId.DecResCrit);
                var incPer = bonus.GetValue(BonusId.IncResCritRate);
                var decPer = bonus.GetValue(BonusId.DecResCritRate);

                var finalRate = baseRate + incPer - decPer;
                var multiplier = BigInteger.Add(10000, finalRate);
                var value = (basic + inc - dec) * multiplier / 10000;
                value = ClampNonNegative(value);

                SetValue(AttributeId.ResCrit, value);
                SetValue(AttributeId.ResCritRate, finalRate);
            }

            // LifeStealRate (吸血率: 直接万分比相加)
            {
                var basic = GetValue(AttributeId.LifeStealRate);
                var inc = bonus.GetValue(BonusId.IncLifeStealRate);
                var dec = bonus.GetValue(BonusId.DecLifeStealRate);
                var value = basic + inc - dec;
                value = ClampNonNegative(value);
                SetValue(AttributeId.LifeStealRate, value);
            }

            // AttackDistance (射程: 基础 + inc - dec, 要求 > 0)
            {
                var basic = GetValue(AttributeId.AttackDistance);
                var inc = bonus.GetValue(BonusId.IncAttackDistance);
                var dec = bonus.GetValue(BonusId.DecAttackDistance);
                var value = basic + inc - dec;
                value = ensurePositive ? EnsurePositive(value) : ClampNonNegative(value); // 保证 >0
                SetValue(AttributeId.AttackDistance, value);
            }

            // 下面添加对所有伤害/受到伤害/各类技能伤害/治疗效果（均为万分比）直接相加的处理

            // AllMakeDamageRate (造成所有伤害)
            {
                var basic = GetValue(AttributeId.AllMakeDamageRate);
                var inc = bonus.GetValue(BonusId.IncAllMakeDamageRate);
                var dec = bonus.GetValue(BonusId.DecAllMakeDamageRate);
                var value = basic + inc - dec;
                SetValue(AttributeId.AllMakeDamageRate, value);
            }

            // AllTakeDamageRate (受到所有伤害)
            {
                var basic = GetValue(AttributeId.AllTakeDamageRate);
                var inc = bonus.GetValue(BonusId.IncAllTakeDamageRate);
                var dec = bonus.GetValue(BonusId.DecAllTakeDamageRate);
                var value = basic + inc - dec;
                SetValue(AttributeId.AllTakeDamageRate, value);
            }

            // MakeNormalAttackDamageRate (造成普通攻击伤害)
            {
                var basic = GetValue(AttributeId.MakeNormalAttackDamageRate);
                var inc = bonus.GetValue(BonusId.IncMakeNormalAttackDamageRate);
                var dec = bonus.GetValue(BonusId.DecMakeNormalAttackDamageRate);
                var value = basic + inc - dec;
                SetValue(AttributeId.MakeNormalAttackDamageRate, value);
            }

            // TakeNormalAttackDamageRate (受到普通攻击伤害)
            {
                var basic = GetValue(AttributeId.TakeNormalAttackDamageRate);
                var inc = bonus.GetValue(BonusId.IncTakeNormalAttackDamageRate);
                var dec = bonus.GetValue(BonusId.DecTakeNormalAttackDamageRate);
                var value = basic + inc - dec;
                SetValue(AttributeId.TakeNormalAttackDamageRate, value);
            }

            // MakeActiveSkillDamageRate (造成主动技能伤害)
            {
                var basic = GetValue(AttributeId.MakeActiveSkillDamageRate);
                var inc = bonus.GetValue(BonusId.IncMakeActiveSkillDamageRate);
                var dec = bonus.GetValue(BonusId.DecMakeActiveSkillDamageRate);
                var value = basic + inc - dec;
                SetValue(AttributeId.MakeActiveSkillDamageRate, value);
            }

            // TakeActiveSkillDamageRate (受到主动技能伤害)
            {
                var basic = GetValue(AttributeId.TakeActiveSkillDamageRate);
                var inc = bonus.GetValue(BonusId.IncTakeActiveSkillDamageRate);
                var dec = bonus.GetValue(BonusId.DecTakeActiveSkillDamageRate);
                var value = basic + inc - dec;
                SetValue(AttributeId.TakeActiveSkillDamageRate, value);
            }

            // MakeChaseSkillDamageRate (造成追击技能伤害)
            {
                var basic = GetValue(AttributeId.MakeChaseSkillDamageRate);
                var inc = bonus.GetValue(BonusId.IncMakeChaseSkillDamageRate);
                var dec = bonus.GetValue(BonusId.DecMakeChaseSkillDamageRate);
                var value = basic + inc - dec;
                SetValue(AttributeId.MakeChaseSkillDamageRate, value);
            }

            // TakeChaseSkillDamageRate (受到追击技能伤害)
            {
                var basic = GetValue(AttributeId.TakeChaseSkillDamageRate);
                var inc = bonus.GetValue(BonusId.IncTakeChaseSkillDamageRate);
                var dec = bonus.GetValue(BonusId.DecTakeChaseSkillDamageRate);
                var value = basic + inc - dec;
                SetValue(AttributeId.TakeChaseSkillDamageRate, value);
            }

            // MakeHealRate (造成治疗效果)
            {
                var basic = GetValue(AttributeId.MakeHealRate);
                var inc = bonus.GetValue(BonusId.IncMakeHealRate);
                var dec = bonus.GetValue(BonusId.DecMakeHealRate);
                var value = basic + inc - dec;
                SetValue(AttributeId.MakeHealRate, value);
            }

            // TakeHealRate (受到治疗效果)
            {
                var basic = GetValue(AttributeId.TakeHealRate);
                var inc = bonus.GetValue(BonusId.IncTakeHealRate);
                var dec = bonus.GetValue(BonusId.DecTakeHealRate);
                var value = basic + inc - dec;
                SetValue(AttributeId.TakeHealRate, value);
            }

            return this;

            // 辅助函数
            BigInteger EnsurePositive(BigInteger v) => v <= 0 ? BigInteger.One : v;
            BigInteger ClampNonNegative(BigInteger v) => v < 0 ? BigInteger.Zero : v;
        }
    }
}