using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;

namespace NeoHookean
{
    struct LoadCycle : IComponentData
    {
        internal const float Ramp = 1.8f;
        internal const float Release = 2.3f;
        internal const float Period = 6f;
        internal float Time;
    }

    struct LoadInput
    {
        internal float3 Gravity;
        internal bool Manual;
        internal int4 Selected;
        internal float3 Offset;
    }

    [InternalBufferCapacity(0)]
    struct Node : IBufferElementData
    {
        internal float3 Rest, Position, Velocity, Force, GripOrigin;
        internal float Mass;
    }

    [InternalBufferCapacity(0)]
    struct Tetrahedron : IBufferElementData
    {
        internal int4 Nodes;
        internal float3x3 RestInverse;
        internal float Volume;
    }

    [DisableAutoCreation]
    partial class NeoHookeanSystem : SystemBase
    {
        internal LoadInput Control;

        protected override void OnUpdate()
        {
            Dependency = new StepJob { DeltaTime = SystemAPI.Time.DeltaTime, Control = Control }.Schedule(Dependency);
        }

        // 每个实体是一块软体。相邻单元共享节点，同一块内按顺序累加内力。
        [BurstCompile]
        partial struct StepJob : IJobEntity
        {
            const float Mu = 70f;
            const float Lambda = 140f;
            const float MaxStep = 0.0025f;
            const float DragStiffness = 80f;
            const float MaxDragForce = 3f;
            internal float DeltaTime;
            internal LoadInput Control;

            void Execute(ref LoadCycle cycle, ref DynamicBuffer<Node> nodes, in DynamicBuffer<Tetrahedron> elements)
            {
                int count = (int)math.ceil(DeltaTime / MaxStep);
                float dt = DeltaTime / count;
                for (int step = 0; step < count; step++)
                {
                    cycle.Time = Control.Manual ? 0f : cycle.Time + dt;
                    if (cycle.Time >= LoadCycle.Period) cycle.Time -= LoadCycle.Period;
                    for (int i = 0; i < elements.Length; i++)
                        Accumulate(nodes, elements[i]);
                    Integrate(nodes, cycle.Time, dt);
                }
            }

            void Accumulate(DynamicBuffer<Node> nodes, Tetrahedron tet)
            {
                ref Node a = ref nodes.ElementAt(tet.Nodes.x);
                ref Node b = ref nodes.ElementAt(tet.Nodes.y);
                ref Node c = ref nodes.ElementAt(tet.Nodes.z);
                ref Node d = ref nodes.ElementAt(tet.Nodes.w);
                var edges = new float3x3(b.Position - a.Position, c.Position - a.Position, d.Position - a.Position);
                float3x3 f = math.mul(edges, tet.RestInverse);
                float3x3 cof = new float3x3(math.cross(f.c1, f.c2), math.cross(f.c2, f.c0), math.cross(f.c0, f.c1));
                float j = math.dot(f.c0, cof.c0);

                // 稳定型新胡克能量 W = μ/2 (F:F - 3) - μ(J - 1) + (λ + μ)/2 (J - 1)²。
                // P = ∂W/∂F，只用余子式，压缩时无需对变形梯度求逆。
                float3x3 p = Mu * f + ((Lambda + Mu) * (j - 1f) - Mu) * cof;
                float3x3 force = -tet.Volume * math.mul(p, math.transpose(tet.RestInverse));
                b.Force += force.c0;
                c.Force += force.c1;
                d.Force += force.c2;
                a.Force -= force.c0 + force.c1 + force.c2;

                // 与建网格时的质量分配一致，每个单元只贡献一次自身的重量。
                float3 weight = Control.Gravity * (tet.Volume * 0.25f);
                a.Force += weight;
                b.Force += weight;
                c.Force += weight;
                d.Force += weight;
            }

            void Integrate(DynamicBuffer<Node> nodes, float time, float dt)
            {
                float load = math.smoothstep(0f, LoadCycle.Ramp, time);
                quaternion twist = quaternion.RotateX(math.radians(120f) * load);
                float damping = math.exp(-3.2f * dt);
                for (int i = 0; i < nodes.Length; i++)
                {
                    ref Node node = ref nodes.ElementAt(i);
                    // 左端固定，右端拉伸并扭转。松开后右端也参与自由振动。
                    if (!Control.Manual && node.Rest.x == Specimen.Length && time < LoadCycle.Release)
                    {
                        // 从当前下垂的位置重新夹持，避免切换模式或进入下一周期时瞬移。
                        if (time <= dt) node.GripOrigin = node.Position;
                        node.Position = math.rotate(twist, math.lerp(node.GripOrigin, node.Rest, load));
                        node.Position.x += Specimen.Length * 0.35f * load;
                        node.Velocity = 0f;
                    }
                    else if (node.Rest.x > 0f)
                    {
                        if (Control.Manual && math.any(Control.Selected == i))
                        {
                            // 四角分别跟随按下时的位置加鼠标位移，限制拉力以减少单元翻转。
                            float3 delta = node.GripOrigin + Control.Offset - node.Position;
                            float pull = math.min(DragStiffness * math.length(delta), MaxDragForce);
                            node.Force += math.normalizesafe(delta) * pull
                                - 2f * math.sqrt(DragStiffness * node.Mass) * node.Velocity;
                        }
                        node.Velocity = (node.Velocity + dt * node.Force / node.Mass) * damping;
                        node.Position += dt * node.Velocity;
                    }
                    node.Force = 0f;
                }
            }
        }
    }
}
