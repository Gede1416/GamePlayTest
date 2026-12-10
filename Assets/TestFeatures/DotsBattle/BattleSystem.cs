using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;

namespace DotsBattle
{
    // 只由 Demo 自己的 World 创建和推进。
    [DisableAutoCreation]
    partial class BattleSystem : SystemBase
    {
        static readonly ProfilerMarker decisionSnapshotSchedule = new ProfilerMarker("DotsBattle.SnapshotJob.Schedule.BeforeDecision");
        static readonly ProfilerMarker gridSchedule = new ProfilerMarker("DotsBattle.BuildBattleGridJob.Schedule");
        static readonly ProfilerMarker fighterSchedule = new ProfilerMarker("DotsBattle.FighterJob.Schedule");
        static readonly ProfilerMarker fighterWait = new ProfilerMarker("DotsBattle.FighterJob.WaitForChain");
        static readonly ProfilerMarker contactSnapshotSchedule = new ProfilerMarker("DotsBattle.SnapshotJob.Schedule.BeforeContact");
        static readonly ProfilerMarker contactSchedule = new ProfilerMarker("DotsBattle.BodyContactJob.Schedule");
        static readonly ProfilerMarker bulletSchedule = new ProfilerMarker("DotsBattle.BulletJob.Schedule");
        static readonly ProfilerMarker bulletWait = new ProfilerMarker("DotsBattle.BulletJob.WaitForChain");
        static readonly ProfilerMarker lifeSchedule = new ProfilerMarker("DotsBattle.LifeJob.Schedule");

        EntityQuery fighters;
        EntityArchetype bulletType;
        BattleGrid grid;
        GpuBodyContacts gpuContacts;
        internal ComputeShader ContactShader { private get; set; }
        internal bool UseGpuContacts { private get; set; }
        internal bool UseSpatialGrid { get; set; } = true;
        internal int UpdateFrameInterval { get; set; } = 1;
        internal bool AllowUnitDeath { get; set; } = true;

        protected override void OnCreate()
        {
            grid = new BattleGrid(Allocator.Persistent);
            EntityManager.CreateSingleton(new BattleFrame { CurrentFrame = -1, UpdateInterval = 1 });
            fighters = GetEntityQuery(typeof(Life), typeof(Position), typeof(Velocity),
                typeof(BodyObb), typeof(BodyMotion), typeof(Squad));
            bulletType = EntityManager.CreateArchetype(typeof(Bullet), typeof(Position),
                typeof(Velocity), typeof(Squad), typeof(Damage), typeof(AttackRange),
                typeof(Circle), typeof(Lifetime));
        }

        protected override void OnDestroy()
        {
            gpuContacts?.Dispose();
            grid.Dispose();
        }

        protected override void OnUpdate()
        {
            var frame = SystemAPI.GetSingleton<BattleFrame>();
            frame.CurrentFrame++;
            frame.UpdateInterval = math.max(1, UpdateFrameInterval);
            frame.UpdateIndex = (int)(frame.CurrentFrame % frame.UpdateInterval);
            SystemAPI.SetSingleton(frame);
            using var targets = new NativeArray<TargetPose>(fighters.CalculateEntityCount(), Allocator.TempJob);
            using var attacks = new EntityCommandBuffer(Allocator.TempJob);
            float delta = SystemAPI.Time.DeltaTime;
            // 全员根据同一份步初位置选敌，避免遍历顺序影响后行动的队伍。
            JobHandle snapshot;
            using (decisionSnapshotSchedule.Auto())
                snapshot = new SnapshotJob { Targets = targets }.Schedule(fighters, Dependency);
            if (UseSpatialGrid)
            {
                if (grid.Cells.Capacity < targets.Length) grid.Cells.Capacity = targets.Length;
                using (gridSchedule.Auto())
                    snapshot = new BuildBattleGridJob { Targets = targets, Grid = grid }.Schedule(snapshot);
            }

            JobHandle fighter;
            using (fighterSchedule.Auto())
                fighter = new FighterJob { Frame = frame, Targets = targets, Grid = grid, UseGrid = UseSpatialGrid, Delta = delta,
                    BulletType = bulletType, RangedUnits = GetComponentLookup<Ranged>(true), Commands = attacks.AsParallelWriter() }
                    .ScheduleParallel(snapshot);
            using (fighterWait.Auto())
                fighter.Complete();

            attacks.Playback(EntityManager);

            using var impacts = new EntityCommandBuffer(Allocator.TempJob);
            // 移动完成后刷新碰撞体；全部近战与子弹命中入账之后才统一扣血。
            using (contactSnapshotSchedule.Auto())
                snapshot = new SnapshotJob { Targets = targets }.Schedule(fighters, default);

            JobHandle contacts;
            if (UseGpuContacts && ContactShader && SystemInfo.supportsComputeShaders && targets.Length > 1)
            {
                snapshot.Complete();
                gpuContacts ??= new GpuBodyContacts(ContactShader);
                gpuContacts.Solve(targets, GetComponentLookup<Position>(), GetComponentLookup<BodyMotion>());
                // 弹道查询要使用推挤后的格子。
                contacts = UseSpatialGrid ? new BuildBattleGridJob { Grid = grid, Targets = targets }.Schedule() : default;
            }
            else
            {
                using (contactSchedule.Auto())
                    contacts = new BodyContactJob { Bodies = targets, Grid = grid, UseGrid = UseSpatialGrid,
                        Positions = GetComponentLookup<Position>(), Motions = GetComponentLookup<BodyMotion>() }.Schedule(snapshot);
            }

            JobHandle bullet;
            using (bulletSchedule.Auto())
                bullet = new BulletJob { Targets = targets, Grid = grid, UseGrid = UseSpatialGrid, Delta = delta,
                    Commands = impacts.AsParallelWriter() }.ScheduleParallel(contacts);
            using (bulletWait.Auto())
                bullet.Complete();
            impacts.Playback(EntityManager);
            using (lifeSchedule.Auto())
                Dependency = new LifeJob { MinimumHp = AllowUnitDeath ? 0 : 1 }.ScheduleParallel(default(JobHandle));
        }
    }
}
