using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;

namespace DotsBattle
{
    // 只由 Demo 自己的 World 创建和推进。
    [DisableAutoCreation]
    partial class BattleSystem : SystemBase
    {
        EntityQuery fighters;
        EntityArchetype bulletType;
        BattleGrid grid;
        internal bool UseSpatialGrid { get; set; } = true;

        protected override void OnCreate()
        {
            grid = new BattleGrid(Allocator.Persistent);
            fighters = GetEntityQuery(typeof(Life), typeof(Position), typeof(Velocity),
                typeof(BodyObb), typeof(BodyMotion), typeof(Squad));
            bulletType = EntityManager.CreateArchetype(typeof(Bullet), typeof(Position),
                typeof(Velocity), typeof(Squad), typeof(Damage), typeof(AttackRange),
                typeof(Circle), typeof(Lifetime));
        }

        protected override void OnDestroy() => grid.Dispose();

        protected override void OnUpdate()
        {
            using var targets = new NativeArray<TargetPose>(fighters.CalculateEntityCount(), Allocator.TempJob);
            using var attacks = new EntityCommandBuffer(Allocator.TempJob);
            float delta = SystemAPI.Time.DeltaTime;
            // 全员根据同一份步初位置选敌，避免遍历顺序影响后行动的队伍。
            var snapshot = new SnapshotJob { Targets = targets }.Schedule(fighters, Dependency);
            if (UseSpatialGrid)
            {
                if (grid.Cells.Capacity < targets.Length) grid.Cells.Capacity = targets.Length;
                snapshot = new BuildBattleGridJob { Targets = targets, Grid = grid }.Schedule(snapshot);
            }

            new FighterJob { Targets = targets, Grid = grid, UseGrid = UseSpatialGrid, Delta = delta, BulletType = bulletType,
                RangedUnits = GetComponentLookup<Ranged>(true), Commands = attacks.AsParallelWriter() }
                .ScheduleParallel(snapshot).Complete();

            attacks.Playback(EntityManager);

            using var impacts = new EntityCommandBuffer(Allocator.TempJob);
            // 移动完成后刷新碰撞体；全部近战与子弹命中入账之后才统一扣血。
            snapshot = new SnapshotJob { Targets = targets }.Schedule(fighters, default);

            var contacts = new BodyContactJob { Bodies = targets, Grid = grid, UseGrid = UseSpatialGrid, Positions = GetComponentLookup<Position>(),
                Motions = GetComponentLookup<BodyMotion>() }.Schedule(snapshot);
                
            new BulletJob { Targets = targets, Grid = grid, UseGrid = UseSpatialGrid, Delta = delta, Commands = impacts.AsParallelWriter() }
                .ScheduleParallel(contacts).Complete();
            impacts.Playback(EntityManager);
            Dependency = new LifeJob().ScheduleParallel(default(JobHandle));
        }
    }
}
