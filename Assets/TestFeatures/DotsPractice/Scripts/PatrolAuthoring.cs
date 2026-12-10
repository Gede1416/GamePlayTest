using DotsPractice;
using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

public class PatrolAuthoring : MonoBehaviour
{
    public bool HasVeloctiy = false;
    public Vector3 Veloctiy = new Vector3(2f, 0f, 0f);
    public float lifeTime = 0f;
}

public class PatrolAuthoringBaker : Baker<PatrolAuthoring>
{
    public override void Bake(PatrolAuthoring authoring)
    {
        var entity = GetEntity(TransformUsageFlags.Dynamic);
        AddComponent(entity, new PatrolTag());
        if (authoring.HasVeloctiy)
        {
            AddComponent(entity, new PatrolVelocity
            {
                Value = new float3
                {
                    x = authoring.Veloctiy.x,
                    y = authoring.Veloctiy.y,
                    z = authoring.Veloctiy.z
                }
            });
        }
        if (authoring.lifeTime > 0)
        {
            AddComponent(entity
            , new PatrolLifetime { Remaining = authoring.lifeTime });
        }
    }
}

[BurstCompile]
[WithAll(typeof(PatrolTag))]
[WithAll(typeof(PatrolLifetime))]
public partial struct PatrolMoveJob : IJobEntity
{
    public float DeltaTime;
    public void Execute(ref LocalTransform pose, ref PatrolLifetime lifeTime, in PatrolVelocity velocity)
    {
        pose.Position += DeltaTime * velocity.Value;
        lifeTime.Remaining -= DeltaTime;
    }
}

public partial struct PatrolMoveSystem : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<PatrolTag>();
    }

    public void OnUpdate(ref SystemState state)
    {
        float deltaTime = SystemAPI.Time.DeltaTime;
        var job = new PatrolMoveJob { DeltaTime = deltaTime };
        state.Dependency = job.ScheduleParallel(state.Dependency);
    }
}

[UpdateAfter(typeof(PatrolMoveSystem))]
public partial struct PartolLifeSystem : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<PatrolLifetime>();
    }

    public void OnUpdate(ref SystemState state)
    {
        var ecbSingleton = SystemAPI.GetSingleton<EndSimulationEntityCommandBufferSystem.Singleton>();
        var ecb = ecbSingleton.CreateCommandBuffer(state.WorldUnmanaged);
        foreach (var (lifeTime, entity)
        in SystemAPI.Query<RefRW<PatrolLifetime>>()
                    .WithAll<PatrolTag>()
                    .WithEntityAccess())
        {
            lifeTime.ValueRW.Remaining -= SystemAPI.Time.DeltaTime;
            if (lifeTime.ValueRW.Remaining <= 0)
            {
                ecb.DestroyEntity(entity);
            }
        }
    }
}
