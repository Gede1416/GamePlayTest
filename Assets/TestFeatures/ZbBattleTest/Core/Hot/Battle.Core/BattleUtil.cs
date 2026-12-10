using System.Numerics;

namespace ZbBattleTest.Core
{
    public static class BattleUtil
    {
        /**
         * 伤害damage(未暴击) = Attacker.atk × skillsMult / 10000 × Attacker.atk / ( Attacker.atk + (Defender.def - Attacker.arp)) × ( 10000 +  Attacker.allDamIncPer - Attacker.allDamDecPer + Attacker.技能类型伤害提高 - Attacker.技能类型伤害降低 + Defender.getAllDamIncPer - Defender.getAllDamDecPer + Defender.受到技能类型伤害提高 - Defender.受到技能类型伤害降低 + 职业克制参数 ) / 10000 / 伤害控制参数
         * 伤害damage(暴击) = damage(未暴击) × ( critDamPer) / 10000
         */
        public static BigInteger CalDamage(BattleUnit battleUnit, BattleUnit target, Buff buff, int skillsMult, long actionTime)
        {
            battleUnit.BattleMap.AttackTimes++;

            var skillItem = buff.BuffCreator.CastSkillParams.Skill.SkillItem;

            var atk = battleUnit.FinalAttribute.GetValue(AttributeId.Atk); // 攻击方攻击力
            var def = target.FinalAttribute.GetValue(AttributeId.Def); // 防守方防御力
            var breakDef = battleUnit.FinalAttribute.GetValue(AttributeId.BreakDef); // 攻击方破防值

            var effectiveDef = def - breakDef;
            if (effectiveDef < 0) effectiveDef = BigInteger.Zero;

            var damageModifyFactor = new BigInteger(10000);
            damageModifyFactor += battleUnit.FinalAttribute.GetDamageRate(skillItem.Type, true);
            damageModifyFactor += target.FinalAttribute.GetDamageRate(skillItem.Type, false);
            if (IsCareerCounter(battleUnit, target))
            {
                damageModifyFactor += LocalBattleData.CareerCounterRate; // 相克加成
            }

            if (damageModifyFactor < 0) damageModifyFactor = BigInteger.Zero; // 减伤叠加最多将伤害降为 0，避免伤害系数反转为负数

            // 未暴击的伤害计算公式
            var damage = atk * skillsMult * atk / (atk + effectiveDef) * damageModifyFactor * 1000 / 10000 / 10000 / LocalBattleData.DamageDivisor;

            var crit = battleUnit.FinalAttribute.GetValue(AttributeId.Crit); // 暴击率
            var resCrit = target.FinalAttribute.GetValue(AttributeId.ResCrit); // 抗暴率
            if (battleUnit.BattleMap.RandUtil.RandomInt(0, 10000) <= (crit * 10000 / (crit + resCrit))) // 是否暴击
            {
                damage = damage * battleUnit.FinalAttribute.GetValue(AttributeId.CritDamage) / 10000;
            }

            return damage;
        }

        private static bool IsCareerCounter(BattleUnit battleUnit, BattleUnit target)
        {
            switch (battleUnit.Career)
            {
                case Career.One when target.Career == Career.Two:
                case Career.Two when target.Career == Career.Three:
                case Career.Three when target.Career == Career.One:
                    return true;
                default:
                    return false;
            }
        }

        /**
         * 治疗量healAmount = Attacker.hpInit × skillsMult × ( 10000 + Attacker.healIncPer - Attacker.healDecPer + Defender.getHealIncPer - Defender.getHealDecPer ) / 10000
         * 其中：hpInit：英雄初始总血量
         */
        public static BigInteger CalHeal(BattleUnit battleUnit, int skillsMult, long actionTime)
        {
            var maxHp = battleUnit.FinalAttribute.GetValue(AttributeId.MaxHp); // 治疗方最大生命值
            var healIncPer = battleUnit.FinalAttribute.GetValue(AttributeId.MakeHealRate); // 治疗加成百分比
            healIncPer += battleUnit.FinalAttribute.GetValue(AttributeId.TakeHealRate); // 受到治疗加成百分比

            var heal = maxHp * skillsMult * (10000 + healIncPer) / 10000 / 10000;
            return heal;
        }

        public static void MakeDamage(BattleUnit attacker, BattleUnit defender, BigInteger damage, Buff buff, long actionTime)
        {
            if (defender.Uuid.Type == BattleUnitType.Hero && defender.BattleMap.IsHeroImmuneDamage)
            {
                return;
            }

            var goldenShield = defender.TryGetBuffByType(BuffType.GoldenShield);
            if (goldenShield != null)
            {
                goldenShield.CostLayer(1, actionTime);
                return;
            }

            if (damage < 0)
            {
                LogAdapter.Error($"BattleUnit.MakeDamage damage < 0, damage: {damage}");
                return;
            }

            damage = defender.DecHp(damage, actionTime, new HpChangeArgs
            {
                Reason = HpChangeReason.Attacked,
                SourceUuid = attacker.Uuid,
            });

            // LogAdapter.Error($"BattleUnit.MakeDamage, attacker: {attacker.Uuid}, defender: {defender.Uuid}, damage: {damage}, buff: {buff.BuffItem.ID}");


            if (defender.Hp == 0)
            {
                defender.State = BattleUnitState.Dead;
                defender.Killer = attacker.Uuid;
            }

            defender.AddAttackerUnitUuid(attacker.Uuid);

            var heal = damage * attacker.FinalAttribute.GetValue(AttributeId.LifeStealRate) / 10000;
            if (heal > 0)
            {
                attacker.IncHp(heal, actionTime, new HpChangeArgs
                {
                    Reason = HpChangeReason.StealingHealed,
                    SourceUuid = attacker.Uuid,
                    TargetUuid = defender.Uuid,
                });
            }

            attacker.TriggerBuffCreators(BuffCreatorTriggerType.MakeDamage, new BuffTriggerContext
            {
                SkillType = buff.BuffCreator.CastSkillParams.Skill.SkillItem.Type,
                TargetUnitUuid = defender.Uuid,
            }, actionTime);

            defender.TriggerBuffCreators(BuffCreatorTriggerType.TakeDamage, new BuffTriggerContext
            {
                SkillType = buff.BuffCreator.CastSkillParams.Skill.SkillItem.Type,
            }, actionTime);
        }

        public static void MakeHeal(BattleUnit source, BattleUnit target, BigInteger healAmount, Buff buff, long actionTime)
        {
            if (healAmount < 0)
            {
                LogAdapter.Error($"BattleUnit.MakeHeal healAmount < 0, healAmount: {healAmount}");
                return;
            }

            target.IncHp(healAmount, actionTime, new HpChangeArgs
            {
                Reason = HpChangeReason.Healed,
                SourceUuid = source.Uuid,
            });

            target.TriggerBuffCreators(BuffCreatorTriggerType.TakeHeal, new BuffTriggerContext
            {
                SkillType = buff.BuffCreator.CastSkillParams.Skill.SkillItem.Type,
            }, actionTime);
        }
    }

    public enum Career
    {
        One = 1,
        Two = 2,
        Three = 3,
    }
}
