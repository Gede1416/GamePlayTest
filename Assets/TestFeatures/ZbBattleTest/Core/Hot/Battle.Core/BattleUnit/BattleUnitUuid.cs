using System;

namespace ZbBattleTest.Core
{
    public struct BattleUnitUuid : IEquatable<BattleUnitUuid>
    {
        public static BattleUnitUuid Empty = new BattleUnitUuid(BattleUnitType.None, 0);

        public readonly BattleUnitType Type;
        public readonly long Uuid;

        public BattleUnitUuid(BattleUnitType type, long uuid)
        {
            Type = type;
            Uuid = uuid;
        }

        public static BattleUnitUuid NewHeroBattleUnitUuid(long heroUuid)
        {
            return new BattleUnitUuid(BattleUnitType.Hero, heroUuid);
        }

        public static BattleUnitUuid NewMonsterBattleUnitUuid(long monsterUuid)
        {
            return new BattleUnitUuid(BattleUnitType.Monster, monsterUuid);
        }

        public static BattleUnitUuid NewBossBattleUnitUuid(long bossUuid)
        {
            return new BattleUnitUuid(BattleUnitType.Boss, bossUuid);
        }

        public bool Equals(BattleUnitUuid other)
        {
            return Type == other.Type && Uuid == other.Uuid;
        }

        public override bool Equals(object obj)
        {
            return obj is BattleUnitUuid other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine((int)Type, Uuid);
        }

        public override string ToString()
        {
            return $"[Type: {Type}, Uuid: {Uuid}]";
        }
    }
}