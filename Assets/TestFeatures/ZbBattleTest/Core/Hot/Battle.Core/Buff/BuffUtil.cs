namespace ZbBattleTest.Core
{
    public static class BuffUtil
    {
        public static int GetBuffDuration(this EffectDefinition buffItem, Skill skill)
        {
            var level = skill.SkillLevel;
            var maxLevel = skill.SkillItem.MaxLevel;
            var baseDuration = buffItem.Duration;
            var maxDuration = buffItem.MaxLevelDuration;

            return GetValueByLevel(level, maxLevel, baseDuration, maxDuration);
        }

        public static string GetBuffCreatorTriggerParam(this EffectDefinition buffItem, Skill skill, int index)
        {
            var level = skill.SkillLevel;
            var maxLevel = skill.SkillItem.MaxLevel;
            var baseParam = buffItem.BasicSkillTriggerParamList[index];
            var maxParam = buffItem.MaxLevelBasicSkillTriggerParamList[index];

            if (!int.TryParse(baseParam, out var baseValue) || !int.TryParse(maxParam, out var maxValue))
            {
                return baseParam;
            }

            return GetValueByLevel(level, maxLevel, baseValue, maxValue).ToString();
        }

        public static string GetBuffParam(this EffectDefinition buffItem, Skill skill, int index)
        {
            var level = skill.SkillLevel;
            var maxLevel = skill.SkillItem.MaxLevel;
            var baseParam = buffItem.BasicSkillParamList[index];
            var maxParam = buffItem.MaxBasicSkillParamList[index];

            if (!int.TryParse(baseParam, out var baseValue) || !int.TryParse(maxParam, out var maxValue))
            {
                return baseParam;
            }

            return GetValueByLevel(level, maxLevel, baseValue, maxValue).ToString();
        }

        private static int GetValueByLevel(int level, int maxLevel, int baseValue, int maxValue)
        {
            if (maxLevel <= 1)
            {
                return baseValue;
            }

            var value = baseValue + (maxValue - baseValue) * (level - 1) / (maxLevel - 1);
            return value;
        }
    }
}