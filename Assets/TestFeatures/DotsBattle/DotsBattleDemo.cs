using System.Collections.Generic;
using Unity.Collections;
using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace DotsBattle
{
    public sealed class DotsBattleDemo : MonoBehaviour
    {
        [SerializeField] Material sourceMaterial;
        [SerializeField] ComputeShader bodyContactShader;
        [SerializeField, Tooltip("使用 GPU 计算单位推挤；关闭后可对照 CPU 耗时")] bool useGpuContacts = true;
        [SerializeField, Min(0), Tooltip("每个队伍启用时生成的近战单位数")] int meleePerTeam = 100;
        [SerializeField, Min(0), Tooltip("每个队伍启用时生成的远程单位数")] int rangedPerTeam = 100;
        [SerializeField, Tooltip("按区域寻敌并筛选碰撞候选，播放中切换于下一物理步生效")] bool useSpatialGrid = true;
        [SerializeField, Tooltip("每个物理步只让一组单位寻敌和决定攻击")] bool useFrameSlicing;
        [SerializeField, Min(1), Tooltip("分组数量，也是同一单位两次决策间隔的物理帧数")] int updateFrameInterval = 4;
        [SerializeField, Tooltip("允许单位阵亡。关闭时，存活单位受到伤害后至少保留 1 点生命")] bool allowUnitDeath = true;
        const int FormationWidth = 20;
        const float RowSpacing = 0.75f;
        const int MaxInstancesPerDraw = 1023;
        World world;
        BattleSystem battle;
        EntityQuery units;
        EntityQuery bullets;
        Mesh cube;
        Mesh sphere;
        readonly Material[] colors = new Material[2];
        readonly List<Matrix4x4>[] batches = new List<Matrix4x4>[6];
        readonly Matrix4x4[] drawMatrices = new Matrix4x4[MaxInstancesPerDraw];

        void OnEnable()
        {
            world = new World("DOTS Battle");
            var em = world.EntityManager;
            battle = world.GetOrCreateSystemManaged<BattleSystem>();
            battle.ContactShader = bodyContactShader;
            units = em.CreateEntityQuery(typeof(Life));
            bullets = em.CreateEntityQuery(typeof(Bullet));
            int meleeRows = Mathf.CeilToInt(meleePerTeam / (float)FormationWidth);
            float rangedOffset = meleeRows > 0 ? meleeRows * RowSpacing + 0.25f : 0f;
            SpawnFormation(em, false, meleePerTeam, 0f);
            SpawnFormation(em, true, rangedPerTeam, rangedOffset);
            cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            sphere = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            for (int i = 0; i < batches.Length; i++) batches[i] = new List<Matrix4x4>(200);
            for (int i = 0; i < colors.Length; i++)
                colors[i] = new Material(sourceMaterial) { enableInstancing = true,
                    color = i == 0 ? new Color(0.1f, 0.75f, 1f) : new Color(1f, 0.35f, 0.15f) };
        }

        void FixedUpdate()
        {
            world.SetTime(new TimeData(Time.fixedTimeAsDouble, Time.fixedDeltaTime));
            battle.UseSpatialGrid = useSpatialGrid;
            battle.UseGpuContacts = useGpuContacts;
            battle.UpdateFrameInterval = useFrameSlicing ? updateFrameInterval : 1;
            battle.AllowUnitDeath = allowUnitDeath;
            battle.Update();
        }

        void LateUpdate()
        {
            var em = world.EntityManager;
            foreach (var batch in batches) batch.Clear();
            using var fighters = units.ToEntityArray(Allocator.Temp);
            foreach (var unit in fighters)
            {
                if (!em.GetComponentData<Life>(unit).isLive) continue;
                int team = em.GetComponentData<Squad>(unit).Id;
                int kind = em.HasComponent<Melee>(unit) ? 0 : 1;
                var half = em.GetComponentData<BodyObb>(unit).HalfSize;
                batches[team * 3 + kind].Add(Pose(em, unit, new Vector3(2 * half.x, 0.35f, 2 * half.y)));
            }
            using var shots = bullets.ToEntityArray(Allocator.Temp);
            foreach (var shot in shots)
            {
                int team = em.GetComponentData<Squad>(shot).Id;
                float diameter = 2 * em.GetComponentData<Circle>(shot).Radius;
                batches[team * 3 + 2].Add(Pose(em, shot, Vector3.one * diameter));
            }
            for (int i = 0; i < batches.Length; i++)
            {
                var batch = batches[i];
                for (int start = 0; start < batch.Count; start += MaxInstancesPerDraw)
                {
                    int count = Mathf.Min(MaxInstancesPerDraw, batch.Count - start);
                    batch.CopyTo(start, drawMatrices, 0, count);
                    Graphics.DrawMeshInstanced(i % 3 == 2 ? sphere : cube, 0, colors[i / 3], drawMatrices, count);
                }
            }
        }

        void OnDisable()
        {
            if (world.IsCreated) world.Dispose();
            foreach (var material in colors) Destroy(material);
        }

        static void SpawnFormation(EntityManager em, bool ranged, int count, float depthOffset)
        {
            if (count <= 0) return;
            int columns = Mathf.Min(count, FormationWidth);
            var type = em.CreateArchetype(ranged ? typeof(Ranged) : typeof(Melee), typeof(Squad),
                typeof(Life), typeof(Position), typeof(Velocity), typeof(Damage), typeof(Cooldown),
                typeof(AttackRange), typeof(BodyObb), typeof(BodyMotion), typeof(IncomingHit));
            for (int team = 0; team < 2; team++)
            {
                float facing = team == 0 ? 1 : -1;
                for (int i = 0; i < count; i++)
                {
                    var unit = em.CreateEntity(type);
                    float depth = 3f + depthOffset + i / columns * RowSpacing;
                    float side = (i % columns - (columns - 1) * 0.5f) * 0.8f;
                    em.SetComponentData(unit, new Position { Value = new float2(-facing * depth, side) });
                    em.SetComponentData(unit, new Velocity { Direction = new float2(facing, 0), Speed = ranged ? 1.5f : 2f });
                    em.SetComponentData(unit, new Squad { Id = team });
                    em.SetComponentData(unit, new Life { hp = ranged ? 30 : 60, isLive = true });
                    em.SetComponentData(unit, new Damage { Amount = ranged ? 6 : 10 });
                    em.SetComponentData(unit, new Cooldown { Interval = ranged ? 0.9f : 0.65f });
                    em.SetComponentData(unit, new AttackRange { Value = ranged ? 6f : 0.7f });
                    em.SetComponentData(unit, new BodyObb { HalfSize = ranged ? new float2(0.15f, 0.32f) : new float2(0.27f) });
                }
            }
        }

        static Matrix4x4 Pose(EntityManager em, Unity.Entities.Entity entity, Vector3 size)
        {
            float2 p = em.GetComponentData<Position>(entity).Value;
            float2 d = em.GetComponentData<Velocity>(entity).Direction;
            return Matrix4x4.TRS(new Vector3(p.x, 0, p.y), Quaternion.LookRotation(new Vector3(d.x, 0, d.y)), size);
        }
    }
}
