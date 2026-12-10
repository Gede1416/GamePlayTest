using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using Unity.VisualScripting;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace DotsPractice
{
    public sealed class PatrolBootstrap : MonoBehaviour
    {
        private void Start()
        {
            // 第 1 课：取得默认 World 的 EntityManager，创建 A、B、C 并检查组件值。
            EntityManager em = World.DefaultGameObjectInjectionWorld.EntityManager;
            Unity.Entities.Entity a = em.CreateEntity();
            Unity.Entities.Entity b = em.CreateEntity();
            Unity.Entities.Entity c = em.CreateEntity();

            em.AddComponentData(a, new PatrolTag());
            em.AddComponentData(a, new PatrolVelocity { Value = new float3(2f, 0f, 0f) });
            em.AddComponentData(a, LocalTransform.FromPosition(new float3(0f, 0f, 0f)));

            em.AddComponentData(b, new PatrolTag());
            em.AddComponentData(b, new PatrolVelocity { Value = new float3(2f, 0f, 0f) });
            em.AddComponentData(b, LocalTransform.FromPosition(new float3(0f, 0f, 0f)));

            em.AddComponentData(c, new PatrolVelocity { Value = new float3(2f, 0f, 0f) });
            em.AddComponentData(c, LocalTransform.FromPosition(new float3(0f, 0f, 0f)));

            PatrolVelocity V_a_1 = em.GetComponentData<PatrolVelocity>(a);
            Debug.Log("读值" + V_a_1.Value);
            em.SetComponentData(a, new PatrolVelocity { Value = 4f });
            PatrolVelocity V_a_2 = em.GetComponentData<PatrolVelocity>(a);
            Debug.Log("改值" + V_a_2.Value);

            Debug.Log("读值a:" + typeof(PatrolVelocity) + em.GetComponentData<PatrolVelocity>(a).Value);
            Debug.Log("读值b:" + typeof(PatrolVelocity) + em.GetComponentData<PatrolVelocity>(b).Value);
            Debug.Log("读值c:" + typeof(PatrolVelocity) + em.GetComponentData<PatrolVelocity>(c).Value);
        }
    }

    public partial struct PatrolMoveSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.RequireForUpdate<PatrolTag>();
        }

        void OnUpdate(ref SystemState state)
        {
            float step = SystemAPI.Time.DeltaTime;
            foreach (
            var (pose, velocity)
            in SystemAPI
            .Query<RefRW<LocalTransform>, RefRO<PatrolVelocity>>()
            .WithAll<PatrolTag>())
            {
                pose.ValueRW.Position += velocity.ValueRO.Value * step;
            }
        }
    }
}
