using Unity.Burst;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnitEntity = Unity.Entities.Entity;

namespace DotsBattle
{
    struct TargetPose
    {
        public UnitEntity Entity;
        public float2 Position;
        public float2 Forward;
        public BodyObb Body;
        public BodyMotion Motion;
        public float2 BoundsHalfSize;
        public int Squad;
        public bool Alive;
    }

    [BurstCompile]
    partial struct SnapshotJob : IJobEntity
    {
        public NativeArray<TargetPose> Targets;

        void Execute([EntityIndexInQuery] int index, UnitEntity entity, in Position position,
            in Velocity velocity, in Squad squad, in BodyObb body, in BodyMotion motion, in Life life)
        {
            Targets[index] = new TargetPose { Entity = entity, Position = position.Value,
                Forward = velocity.Direction, Body = body, Motion = motion, Squad = squad.Id, Alive = life.isLive,
                BoundsHalfSize = math.abs(velocity.Direction.yx) * body.HalfSize.x
                    + math.abs(velocity.Direction) * body.HalfSize.y };
        }
    }

    [BurstCompile]
    partial struct FighterJob : IJobEntity
    {
        public BattleFrame Frame;
        [ReadOnly] public NativeArray<TargetPose> Targets;
        [ReadOnly] public BattleGrid Grid;
        public bool UseGrid;
        [ReadOnly] public ComponentLookup<Ranged> RangedUnits;
        public EntityArchetype BulletType;
        public EntityCommandBuffer.ParallelWriter Commands;
        public float Delta;

        void Execute([ChunkIndexInQuery] int key, UnitEntity entity, ref Position position,
            ref Velocity velocity, ref BodyMotion motion, ref Cooldown cooldown, in Life life, in Squad squad,
            in Damage damage, in AttackRange range)
        {
            if (!life.isLive) return;
            cooldown.Remaining = math.max(0, cooldown.Remaining - Delta);
            UnitEntity attackTarget = UnitEntity.Null;
            if (Frame.UpdateInterval == 1 || entity.Index % Frame.UpdateInterval == Frame.UpdateIndex)
            {
                motion.RemainingApproach = 0;
                int nearest = Grid.FindNearest(Targets, position.Value, squad.Id, UseGrid, out float best);
                if (nearest >= 0)
                {
                    var enemy = Targets[nearest];
                    float distance = math.sqrt(best);
                    velocity.Direction = math.normalizesafe(enemy.Position - position.Value, velocity.Direction);
                    if (distance > range.Value + 0.001f)
                        motion.RemainingApproach = distance - range.Value;
                    else
                        attackTarget = enemy.Entity;
                }
            }

            float speed = math.min(velocity.Speed, motion.RemainingApproach / Delta);
            Move(ref position, ref motion, velocity.Direction * speed);
            float advance = math.max(0, math.dot(motion.LinearVelocity, velocity.Direction)) * Delta;
            motion.RemainingApproach = math.max(0, motion.RemainingApproach - advance);
            if (attackTarget == UnitEntity.Null || cooldown.Remaining > 0) return;
            cooldown.Remaining = cooldown.Interval;
            if (!RangedUnits.HasComponent(entity))
            {
                Commands.AppendToBuffer(key, attackTarget, new IncomingHit { Amount = damage.Amount });
                return;
            }

            var bullet = Commands.CreateEntity(key, BulletType);
            Commands.SetComponent(key, bullet, position);
            Commands.SetComponent(key, bullet, squad);
            Commands.SetComponent(key, bullet, damage);
            Commands.SetComponent(key, bullet, new Velocity { Direction = velocity.Direction, Speed = 12f });
            Commands.SetComponent(key, bullet, new Circle { Radius = 0.12f });
            Commands.SetComponent(key, bullet, new AttackRange { Value = range.Value + 1f });
            Commands.SetComponent(key, bullet, new Lifetime { Remaining = 1f });
        }

        void Move(ref Position position, ref BodyMotion motion, float2 desiredVelocity)
        {
            // 限制主动加速度，让接触产生的速度变化能延续到下一步。
            const float acceleration = 12f;
            float2 change = desiredVelocity - motion.LinearVelocity;
            motion.LinearVelocity += math.normalizesafe(change) * math.min(math.length(change), acceleration * Delta);
            position.Value += motion.LinearVelocity * Delta;
        }
    }

    [BurstCompile, WithAll(typeof(Bullet))]
    partial struct BulletJob : IJobEntity
    {
        [ReadOnly] public NativeArray<TargetPose> Targets;
        [ReadOnly] public BattleGrid Grid;
        public bool UseGrid;
        public EntityCommandBuffer.ParallelWriter Commands;
        public float Delta;

        void Execute([ChunkIndexInQuery] int key, UnitEntity entity, ref Position position,
            ref Lifetime lifetime, ref AttackRange range, in Squad squad, in Velocity velocity,
            in Circle circle, in Damage damage)
        {
            float travel = math.min(range.Value, velocity.Speed * math.min(Delta, lifetime.Remaining));
            float2 end = position.Value + velocity.Direction * travel;
            float first = float.PositiveInfinity;
            int hit = -1;
            if (UseGrid)
            {
                // 单位按中心入格，用弹丸半径和单位包围盒扩展整个扫掠区间。
                float2 padding = Grid.MaxHalfSize + circle.Radius;
                int2 lo = BattleGrid.Cell(math.min(position.Value, end) - padding);
                int2 hi = BattleGrid.Cell(math.max(position.Value, end) + padding);
                for (int x = lo.x; x <= hi.x; x++)
                for (int y = lo.y; y <= hi.y; y++)
                    foreach (int i in Grid.Cells.GetValuesForKey(new int2(x, y)))
                        CheckHit(i, position.Value, end, circle.Radius, squad.Id, ref hit, ref first);
            }
            else
            {
                for (int i = 0; i < Targets.Length; i++)
                    CheckHit(i, position.Value, end, circle.Radius, squad.Id, ref hit, ref first);
            }
            position.Value = end;
            range.Value -= travel;
            lifetime.Remaining -= Delta;
            if (hit >= 0)
                Commands.AppendToBuffer(key, Targets[hit].Entity, new IncomingHit { Amount = damage.Amount });
            if (hit >= 0 || lifetime.Remaining <= 0 || range.Value <= 0)
                Commands.DestroyEntity(key, entity);
        }

        void CheckHit(int i, float2 start, float2 end, float radius, int squad, ref int hit, ref float first)
        {
            var target = Targets[i];
            if (!target.Alive || target.Squad == squad) return;
            float fraction = HitFraction(start, end, radius, target.Position, target.Forward, target.Body);
            if (fraction > first || (fraction == first && i >= hit)) return;
            first = fraction;
            hit = i;
        }

        // 把弹道转进 OBB 的局部坐标，求线段首次碰到圆角矩形的比例。
        internal static float HitFraction(float2 start, float2 end, float radius,
            float2 center, float2 forward, BodyObb body)
        {
            float2 right = new float2(forward.y, -forward.x);
            float2 p = new float2(math.dot(start - center, right), math.dot(start - center, forward));
            float2 d = new float2(math.dot(end - start, right), math.dot(end - start, forward));
            float2 half = body.HalfSize;
            if (math.lengthsq(math.max(math.abs(p) - half, 0)) <= radius * radius) return 0;
            float lengthSq = math.lengthsq(d);
            if (lengthSq == 0) return float.PositiveInfinity;
            float first = math.min(Face(p.x, d.x, half.x + radius, p.y, d.y, half.y),
                                   Face(p.y, d.y, half.y + radius, p.x, d.x, half.x));
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            {
                float2 offset = p - half * new float2(x, y);
                float b = math.dot(offset, d);
                float disc = b * b - lengthSq * (math.lengthsq(offset) - radius * radius);
                if (disc < 0) continue;
                float t = (-b - math.sqrt(disc)) / lengthSq;
                if (t >= 0 && t <= 1) first = math.min(first, t);
            }
            return first;
        }

        static float Face(float p, float d, float edge, float side, float drift, float halfSide)
        {
            if (d == 0) return float.PositiveInfinity;
            float t = (-math.sign(d) * edge - p) / d;
            return t >= 0 && t <= 1 && math.abs(side + drift * t) <= halfSide
                ? t : float.PositiveInfinity;
        }
    }

    [BurstCompile]
    partial struct LifeJob : IJobEntity
    {
        public int MinimumHp;

        void Execute(ref Life life, ref DynamicBuffer<IncomingHit> hits)
        {
            foreach (var hit in hits) ApplyDamage(ref life, hit.Amount, MinimumHp);
            hits.Clear();
        }

        internal static void ApplyDamage(ref Life life, int amount, int minimumHp = 0)
        {
            if (!life.isLive) return;
            life.hp = math.max(minimumHp, life.hp - amount);
            life.isLive = life.hp > 0;
        }
    }
}
