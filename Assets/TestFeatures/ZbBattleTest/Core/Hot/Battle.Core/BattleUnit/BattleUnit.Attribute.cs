namespace ZbBattleTest.Core
{
    /**
     * 战斗单位属性
     */
    public partial class BattleUnit
    {
        public readonly Attribute BaseAttribute = new(); // 基础属性 外部传入

        public readonly Bonus BaseBonus = new(); // 属性加成 外部传入

        public Attribute FinalAttribute = new(); // 最终属性, 由基础属性和属性加成（buff，玩家加成）算得

        private readonly Bonus _totalBonusCache = new(); // 重算最终属性时的临时加成缓存，避免每次 new

        // 只更新Buff相关的加成
        public void UpdateFinalAttribute(long actionTime)
        {
            // 旧属性只需要 As 和 MaxHp 两个值做变化判断，先取出来，随后原地重算 FinalAttribute
            var oldAs = FinalAttribute.GetValue(AttributeId.As);
            var oldMaxHp = FinalAttribute.GetValue(AttributeId.MaxHp);

            var totalBonus = _totalBonusCache;
            totalBonus.Clear();
            totalBonus.Add(BaseBonus);

            if (Uuid.Type == BattleUnitType.Monster)
            {
                totalBonus.Add(BattleMap.MonsterExtraBonus);
            }

            foreach (var buff in Buffs)
            {
                if (buff is not BonusBuff bonusBuff || !bonusBuff.IsValid) continue;
                totalBonus.Add(bonusBuff.Bonus);
            }

            FinalAttribute.Clear();
            FinalAttribute.Add(BaseAttribute).ApplyBonus(totalBonus);
            ApplyMonsterStrikeHeroBonuses();

            if (oldAs != FinalAttribute.GetValue(AttributeId.As))
            {
                UpdateRoundTimeAfterAsChanged(actionTime);
            }

            var newMaxHp = FinalAttribute.GetValue(AttributeId.MaxHp);
            if (oldMaxHp < newMaxHp)
            {
                IncHp(newMaxHp - oldMaxHp, actionTime);
                BattleMap.OutputBattleUnitMaxHpChange(this, actionTime);
            }
            else if (oldMaxHp > newMaxHp)
            {
                if (Hp > newMaxHp)
                {
                    DecHp(Hp - newMaxHp, actionTime);
                }
                BattleMap.OutputBattleUnitMaxHpChange(this, actionTime);
            }
        }

        // 更新battle unit的养成相关数据
        // 用于在英雄数据发生变更但BattleUnit已创建时同步变更，目前仅战斗中变更灵宝可能触发
        public void UpdateAttributes(BattleUnitData data, bool updateHp = true)
        {
            if (!data.Uuid.Equals(Uuid))
            {
                LogAdapter.Error($"[ResetData] invalid uuid:{data.Uuid} for unit:{Uuid}");
                return;
            }

            if (updateHp)
            {
                Hp = data.Hp;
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

        /// <summary>在养成与战斗增益计算完成后应用来袭倍率，每次从重算结果开始，避免重复叠加。</summary>
        private void ApplyMonsterStrikeHeroBonuses()
        {
            if (!BattleMap.IsInMonsterStrike || Uuid.Type != BattleUnitType.Hero)
                return;

            var attack = FinalAttribute.GetValue(AttributeId.Atk);
            var moveSpeed = FinalAttribute.GetValue(AttributeId.Ms);
            FinalAttribute.SetValue(AttributeId.Atk, attack * (100L + BattleMap.MonsterStrikeAttackBonusPercent) / 100);
            FinalAttribute.SetValue(AttributeId.Ms, moveSpeed * (100L + BattleMap.MonsterStrikeMoveSpeedBonusPercent) / 100);
            BattleMap.ApplyMonsterStrikeHeroEvent?.Invoke(this);
        }
    }
}
