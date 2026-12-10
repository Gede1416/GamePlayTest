
namespace ZbBattleTest.Core
{
    public abstract partial class Buff
    {
        public readonly long Uuid;

        public readonly EffectDefinition BuffItem; // Buff配置数据

        public BuffCreator BuffCreator; // Buff的创建者

        public int CurrentValue; // 当前Buff层数

        public long EndTime; // Buff结束时间, -1 表示永久

        public bool IsValid = true; // Buff是否有效

        public BattleUnit TargetUnit; // Buff所属的单位

        protected Buff(long uuid, EffectDefinition buffItem, long actionTime)
        {
            Uuid = uuid;
            BuffItem = buffItem;
            CurrentValue = buffItem.InitialLayers;
        }

        public abstract bool Action(long actionTime);

        public abstract void OnInvalid(long actionTime);


        public abstract bool IsEffectiveImmediatelyBuff();

        public virtual void OnOverLay(long actionTime)
        {
        }

        public void OverLay(Buff buff)
        {
            if (BuffItem.MaxLayers <= 0) return;

            CurrentValue += buff.CurrentValue;
            if (CurrentValue > BuffItem.MaxLayers) CurrentValue = BuffItem.MaxLayers;

            EndTime = buff.EndTime; // 刷新结束时间
        }

        public void CostLayer(int cost, long actionTime)
        {
            CurrentValue -= cost;
            if (CurrentValue < 0) CurrentValue = 0;

            if (CurrentValue == 0)
            {
                Invalidate(actionTime);
            }
            else
            {
                OnOverLay(actionTime);
            }
        }

        public void Invalidate1(long actionTime)
        {
            if (!IsValid) return;

            IsValid = false;

            if (this is IIntervalAction) CancelNextActionTask();

            OnInvalid(actionTime);
            
            TargetUnit.BattleMap.OutputRemoveBuff(TargetUnit.Uuid, Uuid, actionTime);
        }

        public void Invalidate(long actionTime)
        {
            if (EndTime > 0) CancelInvalidTask();
            Invalidate1(actionTime);
        }


        public static Buff NewBuff(BuffCreator buffCreator, BattleUnit target, long buffUuid, long actionTime)
        {
            Buff buff;
            var buffItem = buffCreator.BuffItem;

            switch (buffItem.SkillsBasicEffect)
            {
                case (int)BuffType.Damage:
                    buff = new DamageBuff(buffUuid, buffItem, actionTime);
                    break;
                case (int)BuffType.Heal:
                    buff = new HealBuff(buffUuid, buffItem, actionTime);
                    break;
                case (int)BuffType.DoubleHit:
                    buff = new DoubleHitBuff(buffUuid, buffItem, actionTime);
                    break;
                case (int)BuffType.Disarm:
                    buff = new DisarmBuff(buffUuid, buffItem, actionTime);
                    break;
                case (int)BuffType.Confuse:
                    buff = new ConfuseBuff(buffUuid, buffItem, actionTime);
                    break;
                case (int)BuffType.NoHeal:
                    buff = new NoHealBuff(buffUuid, buffItem, actionTime);
                    break;
                case (int)BuffType.GoldenShield:
                    buff = new GoldenShieldBuff(buffUuid, buffItem, actionTime);
                    break;
                case (int)BuffType.Burn:
                    buff = new BurnBuff(buffUuid, buffCreator.CastSkillParams, buffItem, actionTime);
                    break;
                case (int)BuffType.Bleed:
                    buff = new BleedBuff(buffUuid, buffCreator.CastSkillParams, buffItem, actionTime);
                    break;
                case (int)BuffType.Regeneration:
                    buff = new RegenerationBuff(buffUuid, buffCreator.CastSkillParams, buffItem, actionTime);
                    break;
                case (int)BuffType.Immunity:
                    buff = new ImmunityBuff(buffUuid, buffItem, actionTime);
                    break;
                case (int)BuffType.Purge:
                    buff = new PurgeBuff(buffUuid, buffItem, actionTime);
                    break;
                case (int)BuffType.Berserk:
                    buff = new BerserkBuff(buffUuid, buffItem, actionTime);
                    break;
                case (int)BuffType.Bonus:
                    buff = new BonusBuff(buffUuid, buffCreator.CastSkillParams, buffItem, actionTime);
                    break;
                default:
                    LogAdapter.Error($"Buff.NewBuff unknown buff type: {buffItem.SkillsBasicEffect}");
                    return null;
            }

            buff.TargetUnit = target;
            buff.BuffCreator = buffCreator;

            var duration = buffCreator.BuffItem.GetBuffDuration(buffCreator.CastSkillParams.Skill);
            buff.EndTime = actionTime + duration;
            if (duration is 0 or < 0)
            {
                buff.EndTime = duration;
            }

            return buff;
        }
    }
}