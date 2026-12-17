using NeoHookean;
using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;

namespace Gent
{
    // 沿用 NeoHookean 的四面体与节点布局，每个固定格覆盖 3×3 个节点，贯穿整个厚度。
    [BurstCompile(FloatMode = FloatMode.Fast, CompileSynchronously = true)]
    struct GentStep : IJob
    {
        internal const int Side = 5;
        internal const int Samples = Side * 3;
        const float Mu = 70f;
        const float Bulk = 190f;
        const float MaxStep = 0.002f;

        internal DynamicBuffer<Node> Nodes;
        [ReadOnly] internal DynamicBuffer<Tetrahedron> Elements;
        internal int Pins;
        internal float DeltaTime, Jm;
        internal float3 Center, Offset;
        internal float Radius, Strength;

        public void Execute()
        {
            int steps = (int)math.ceil(DeltaTime / MaxStep);
            float dt = DeltaTime / steps;
            float damping = math.exp(-4f * dt);
            for (int step = 0; step < steps; step++)
            {
                for (int i = 0; i < Elements.Length; i++)
                    Accumulate(Elements[i]);
                for (int i = 0; i < Nodes.Length; i++)
                    Integrate(i, dt, damping);
            }
        }

        internal static bool IsPinned(int pins, int index)
        {
            int column = index % Samples / 3;
            int row = Side - 1 - index / Samples % Samples / 3;
            return (pins & (1 << (row * Side + column))) != 0;
        }

        // 在材料坐标中计算权重，抓住后同一批节点随表面移动。
        internal static float Weight(float3 rest, float3 center, float radius)
        {
            return 1f - math.smoothstep(0f, radius, math.distance(rest, center));
        }

        void Accumulate(Tetrahedron tet)
        {
            ref Node a = ref Nodes.ElementAt(tet.Nodes.x);
            ref Node b = ref Nodes.ElementAt(tet.Nodes.y);
            ref Node c = ref Nodes.ElementAt(tet.Nodes.z);
            ref Node d = ref Nodes.ElementAt(tet.Nodes.w);
            var edges = new float3x3(b.Position - a.Position, c.Position - a.Position, d.Position - a.Position);
            float3x3 f = math.mul(edges, tet.RestInverse);
            float3x3 cof = new float3x3(math.cross(f.c1, f.c2), math.cross(f.c2, f.c0), math.cross(f.c0, f.c1));
            float j = math.dot(f.c0, cof.c0);
            float i1 = math.lengthsq(f.c0) + math.lengthsq(f.c1) + math.lengthsq(f.c2);

            // Gent 等容能 -μ Jm/2 ln(1 - (I₁ J^(-2/3) - 3)/Jm)，体积能 K/2 (J - 1)²。
            // 对 F 求导。显式积分在极端压缩和接近链伸长极限时限制奇异项。
            float safeJ = math.max(j, 0.25f);
            float scale = math.pow(safeJ, -2f / 3f);
            float remaining = math.max(0.15f, 1f - (i1 * scale - 3f) / Jm);
            float3x3 p = Mu * scale / remaining * (f - i1 / (3f * safeJ) * cof) + Bulk * (j - 1f) * cof;
            float3x3 force = -tet.Volume * math.mul(p, math.transpose(tet.RestInverse));
            b.Force += force.c0;
            c.Force += force.c1;
            d.Force += force.c2;
            a.Force -= force.c0 + force.c1 + force.c2;
        }

        void Integrate(int index, float dt, float damping)
        {
            ref Node node = ref Nodes.ElementAt(index);
            if (!IsPinned(Pins, index))
            {
                float3 acceleration = node.Force / node.Mass;
                if (Strength > 0f)
                {
                    float weight = Weight(node.Rest, Center, Radius);
                    float3 delta = node.GripOrigin + Offset - node.Position;
                    // 弹簧跟随按下时的表面，限制快速拖动产生的峰值，边缘平滑降到零。
                    float3 pull = math.normalizesafe(delta) * math.min(1400f * math.length(delta), 550f);
                    acceleration += weight * Strength * (pull - 70f * node.Velocity);
                }
                node.Velocity = (node.Velocity + dt * acceleration) * damping;
                node.Position += dt * node.Velocity;
            }
            node.Force = 0f;
        }
    }
}
