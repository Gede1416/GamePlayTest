using Unity.Entities;
using Unity.Mathematics;

namespace DotsPractice
{
    // 第 1 课：在此定义 PatrolTag 和 PatrolVelocity。
    public struct PatrolTag : IComponentData
    {

    }

    public struct PatrolVelocity : IComponentData
    {
        public float3 Value;
    }
    // 第 5 课：在此添加 PatrolLifetime。

    public struct PatrolLifetime : IComponentData
    {
        public float Remaining;
    }

}
