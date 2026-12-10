using Unity.Entities;
using Unity.Mathematics;

namespace DotsBattle
{
    // 每个战斗 World 一份，第一步为第 0 帧。
    struct BattleFrame : IComponentData
    {
        public long CurrentFrame;
        public int UpdateIndex;
        public int UpdateInterval;
    }

    struct Squad : IComponentData { public int Id; }
    struct Life : IComponentData { public int hp; public bool isLive; }
    struct Position : IComponentData { public float2 Value; }
    struct Velocity : IComponentData { public float2 Direction; public float Speed; }
    struct Damage : IComponentData { public int Amount; }
    struct AttackRange : IComponentData { public float Value; }
    struct Cooldown : IComponentData { public float Interval; public float Remaining; }
    struct Lifetime : IComponentData { public float Remaining; }
    // 半尺寸分别沿自身右方、前方，朝向取自 Velocity.Direction。
    struct BodyObb : IComponentData { public float2 HalfSize; }
    // 单位的实际平面速度，寻敌朝向仍由 Velocity.Direction 控制。
    struct BodyMotion : IComponentData
    {
        public float2 LinearVelocity;
        // 两次决策之间沿已选方向继续接近，最多走到上次计算的攻击距离。
        public float RemainingApproach;
    }
    struct Circle : IComponentData { public float Radius; }
    struct Melee : IComponentData { }
    struct Ranged : IComponentData { }
    struct Bullet : IComponentData { }
    struct IncomingHit : IBufferElementData { public int Amount; }
}
