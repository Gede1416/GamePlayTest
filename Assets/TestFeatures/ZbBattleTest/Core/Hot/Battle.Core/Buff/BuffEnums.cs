namespace ZbBattleTest.Core
{
    public enum BuffType
    {
        Damage = 1, // 伤害：即时生效。参数：技能系数（万分位，客户端显示为百分位）ok
        Heal = 2, // 治疗：即时生效。参数：技能系数（万分位，客户端显示为百分位）ok
        DoubleHit = 3, // 连击效果：BUFF，生效期间普攻触发两次，追击仍受自身冷却限制。无参数 ok
        Disarm = 4, // 缴械效果：BUFF，生效期间无法进行普攻。无参数 ok
        Confuse = 5, // 混乱效果：BUFF，生效期间无法发动主动技能。无参数 ok
        NoHeal = 6, // 禁疗效果：BUFF，生效期间无法受到治疗（含即时与持续治疗）。无参数 ok
        GoldenShield = 7, // 金光咒：多层BUFF，生效期间必定免疫一次伤害，免疫后层数-1。参数：叠加层数、最大层数 ok
        Burn = 8, // 灼烧：周期性受伤的BUFF。参数：技能系数（万分位），间隔时间（万分位）ok
        Bleed = 9, // 流血：周期性受伤的BUFF。参数：技能系数（万分位），间隔时间（万分位）ok
        Regeneration = 10, // 回春：周期性治疗的BUFF。参数：技能系数（万分位），间隔时间（万分位）ok
        Immunity = 11, // 免疫：BUFF，生效期间指定的BUFF类型无法叠加。参数：BUFF类型，使用'|'分隔 ok
        Purge = 12, // 净化：即时生效，立即清除指定类型的BUFF。参数：BUFF类型，使用'|'分隔 ok
        Berserk = 13, // 暴走：BUFF，生效期间不分敌我，攻击最近目标。无参数 ok
        Bonus = 14 // 属性提升：BUFF，指定属性提升（可叠加），有提升阈值。参数：属性ID，提升比例（万分位）ok
    }

    public enum BattleState
    {
        None = 0,
        DoubleHit = 1 << 0,
        Disarm = 1 << 1,
        Confuse = 1 << 2,
        NoHeal = 1 << 3,
        Berserk = 1 << 4,
    }


    public enum BuffCreateOccasionType
    {
        Immediately = 0, // 立即生效
        AfterFirstBuff = 1, // 首个BUFF生效后
        AfterLastBuff = 2 // 上一个BUFF生效后
    }

    public enum BuffSelectTargetType
    {
        Self = 0, // 自身
        AllyInArea = 1, // 范围内友方目标
        SelfAndAllyInArea = 2, // 自身和范围内友方目标
        AllyInAreaLowestHpPercent = 3, // 范围内友方目标血量百分比最低
        AllyInAreaHighestHpPercent = 4, // 范围内友方目标血量百分比最高
        Target = 100, // 目标敌人
        EnemyInArea = 101, // 范围内敌人
        EnemyInAreaLowestHpPercent = 102, // 范围内敌人血量百分比最低
        EnemyInAreaHighestHpPercent = 103 // 范围内敌人血量百分比最高
    }

    public enum BuffCreatorTriggerType
    {
        Decided = 0, // 必定触发 无参数
        Probability = 1, // 概率触发 参数：概率 (千分比)
        CastSkill = 2, // 施放技能时触发 参数: 概率 (千分比), 技能类型
        TakeDamage = 3, // 受到伤害时触发 参数: 概率 (千分比), 技能类型
        MakeDamage = 4, // 造成伤害时触发 参数: 概率 (千分比), 技能类型
        TakeHeal = 5, // 受到治疗时触发 参数: 概率 (千分比), 技能类型
    }
}
