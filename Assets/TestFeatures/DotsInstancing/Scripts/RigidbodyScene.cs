using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Physics.Systems;
using Unity.Transforms;
using UnityEngine;
using Collider = Unity.Physics.Collider;
using Entity = Unity.Entities.Entity;

namespace DotsInstancing
{
    internal struct StressBody : IComponentData { }

    [UpdateInGroup(typeof(FixedStepSimulationSystemGroup))]
    [UpdateAfter(typeof(PhysicsSystemGroup))]
    internal partial class StressPhysicsTick : SystemBase
    {
        internal uint Tick { get; private set; }
        protected override void OnCreate() => RequireForUpdate<StressBody>();
        protected override void OnUpdate() => Tick++;
    }

    public sealed class RigidbodyScene : InstancingScene
    {
        World world;
        EntityManager manager;
        EntityQuery bodies;
        Entity floor, ledge;
        StressPhysicsTick physics;
        uint lastTick;
        BlobAssetReference<Collider> box, floorBox, ledgeBox;

        protected override void Setup()
        {
            world = World.DefaultGameObjectInjectionWorld;
            manager = world.EntityManager;
            physics = world.GetOrCreateSystemManaged<StressPhysicsTick>();
            bodies = manager.CreateEntityQuery(typeof(StressBody), ComponentType.ReadOnly<LocalTransform>());
            box = MakeBox(new float3(1));
            int width = (int)math.ceil(math.sqrt(count / 10f));
            float extent = width * 2 + 20;
            var floorSize = new float3(extent, 1, extent);
            var ledgeSize = new float3(width, 1, 5);
            floorBox = MakeBox(floorSize);
            ledgeBox = MakeBox(ledgeSize);
            float3 floorPosition = new float3(0, -0.5f, 0);
            float3 ledgePosition = new float3(0, 3, 0);
            quaternion ledgeRotation = quaternion.RotateZ(0.18f);
            floor = AddStatic(floorBox, floorPosition, quaternion.identity);
            ledge = AddStatic(ledgeBox, ledgePosition, ledgeRotation);

            var archetype = manager.CreateArchetype(typeof(StressBody), typeof(LocalTransform), typeof(LocalToWorld),
                typeof(PhysicsVelocity), typeof(PhysicsMass), typeof(PhysicsCollider), typeof(PhysicsWorldIndex));
            using var entities = new NativeArray<Entity>(count, Allocator.Temp);
            manager.CreateEntity(archetype, entities);
            var mass = PhysicsMass.CreateDynamic(box.Value.MassProperties, 1);
            var random = new Unity.Mathematics.Random(427);
            var colors = new NativeArray<float4>(count + 2, Allocator.Temp);
            for (int i = 0; i < count; i++) colors[i] = new float4(random.NextFloat(0.3f, 1), 0.65f, 0.85f, 1);
            colors[count] = new float4(0.18f, 0.26f, 0.3f, 1);
            colors[count + 1] = new float4(0.95f, 0.55f, 0.2f, 1);
            CreateBatch(colors);
            colors.Dispose();
            var poses = Batch.BeginPoses(count + 2);
            for (int i = 0; i < count; i++)
            {
                var p = new float3((i % width - width * 0.5f) * 1.22f, 6 + i / (width * width) * 1.3f,
                    (i / width % width - width * 0.5f) * 1.22f);
                var transformData = LocalTransform.FromPositionRotation(p, quaternion.RotateY(random.NextFloat(-0.12f, 0.12f)));
                manager.SetComponentData(entities[i], transformData);
                manager.SetComponentData(entities[i], mass);
                manager.SetComponentData(entities[i], new PhysicsCollider { Value = box });
                poses[i] = transformData.ToMatrix();
            }
            poses[count] = float4x4.TRS(floorPosition, quaternion.identity, floorSize);
            poses[count + 1] = float4x4.TRS(ledgePosition, ledgeRotation, ledgeSize);
            Batch.EndPoses(count + 2);
        }

        void LateUpdate()
        {
            if (physics.Tick == lastTick) return;
            lastTick = physics.Tick;
            using var transforms = bodies.ToComponentDataArray<LocalTransform>(Allocator.TempJob);
            var poses = Batch.BeginPoses(count);
            new CopyPoses { transforms = transforms, poses = poses }.Schedule(count, 64).Complete();
            Batch.EndPoses(count);
        }

        protected override void Release()
        {
            if (world != null && world.IsCreated)
            {
                manager.CompleteAllTrackedJobs();
                manager.DestroyEntity(bodies);
                bodies.Dispose();
                if (manager.Exists(floor)) manager.DestroyEntity(floor);
                if (manager.Exists(ledge)) manager.DestroyEntity(ledge);
            }
            if (box.IsCreated) box.Dispose();
            if (floorBox.IsCreated) floorBox.Dispose();
            if (ledgeBox.IsCreated) ledgeBox.Dispose();
        }

        static BlobAssetReference<Collider> MakeBox(float3 size) =>
            Unity.Physics.BoxCollider.Create(new BoxGeometry { Size = size, Orientation = quaternion.identity, BevelRadius = 0.02f });

        Entity AddStatic(BlobAssetReference<Collider> collider, float3 position, quaternion rotation)
        {
            var entity = manager.CreateEntity(typeof(LocalTransform), typeof(LocalToWorld), typeof(PhysicsCollider), typeof(PhysicsWorldIndex));
            var pose = LocalTransform.FromPositionRotation(position, rotation);
            manager.SetComponentData(entity, pose);
            manager.SetComponentData(entity, new LocalToWorld { Value = pose.ToMatrix() });
            manager.SetComponentData(entity, new PhysicsCollider { Value = collider });
            return entity;
        }

        [BurstCompile]
        struct CopyPoses : IJobParallelFor
        {
            [ReadOnly] public NativeArray<LocalTransform> transforms;
            [WriteOnly] public NativeArray<float4x4> poses;
            public void Execute(int i) => poses[i] = transforms[i].ToMatrix();
        }
    }
}
