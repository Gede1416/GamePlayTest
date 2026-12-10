namespace ZbBattleTest.Core
{
    public enum AttributeId
    {
        // 221000 ~ 221032 对应的属性枚举（与注释中的顺序和含义对应）
        MaxHp = 221000, // 血量提高（固定值）
        MaxHpRate = 221001, // 血量加成（万分比）
        Atk = 221002, // 攻击提高（固定值）
        AtkRate = 221003, // 攻击加成（万分比）
        Def = 221004, // 防御提高（固定值）
        DefRate = 221005, // 防御加成（万分比）
        BreakDef = 221006, // 破防提高（固定值）
        BreakDefRate = 221007, // 破防加成（万分比）
        As = 221008, // 攻速提高（固定值）
        AsRate = 221009, // 攻速加成（万分比）
        Ms = 221010, // 移速提高（固定值）
        MsRate = 221011, // 移速加成（万分比）
        Hit = 221012, // 命中提高（固定值）
        HitRate = 221013, // 命中加成（万分比）
        Dodge = 221014, // 闪避提高（固定值）
        DodgeRate = 221015, // 闪避加成（万分比）
        Crit = 221016, // 暴击提高（固定值）
        CritRate = 221017, // 暴击加成（万分比）
        CritDamage = 221018, // 暴击伤害（万分比）
        ResCrit = 221019, // 抗暴提高（固定值）
        ResCritRate = 221020, // 抗暴加成（万分比）
        LifeStealRate = 221021, // 吸血率（万分比）
        AllMakeDamageRate = 221022, // 造成所有伤害（万分比）
        AllTakeDamageRate = 221023, // 受到所有伤害（万分比）
        MakeNormalAttackDamageRate = 221024, // 造成普通攻击伤害（万分比）
        TakeNormalAttackDamageRate = 221025, // 受到普通攻击伤害（万分比）
        MakeActiveSkillDamageRate = 221026, // 造成主动技能伤害（万分比）
        TakeActiveSkillDamageRate = 221027, // 受到主动技能伤害（万分比）
        MakeChaseSkillDamageRate = 221028, // 造成追击技能伤害（万分比）
        TakeChaseSkillDamageRate = 221029, // 受到追击技能伤害（万分比）
        MakeHealRate = 221030, // 造成治疗效果（万分比）
        TakeHealRate = 221031, // 受到治疗效果（万分比）
        AttackDistance = 221032 // 射程（固定值）
    }
}