
namespace ZbBattleTest.Core
{
    public class Skill
    {
        public int SkillLevel;
        public long NextCastTime; // 主动、追击技能的下一次可施放逻辑时间
        public SkillDefinition SkillItem;

        public Skill(uint skillId, int skillLevel)
        {
            SkillItem = LocalBattleData.GetSkill(skillId);
            SkillLevel = skillLevel;
        }
    }

    public enum SkillType
    {
        NormalAttack = 0, // 普攻
        Passive = 1, // 被动
        Active = 2, // 主动
        Chase = 3, // 追击
        All = 999 // 全部技能
    }
}
