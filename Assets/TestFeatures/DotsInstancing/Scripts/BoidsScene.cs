using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace DotsInstancing
{
    public sealed class BoidsScene : InstancingScene
    {
        enum Backend { BRG, DrawMeshInstanced, MeshRenderer }
        [SerializeField, Tooltip("进入播放前选择绘制方式，三种模式共用同一组初值和模拟步长")] Backend backend;
        static readonly Color Tint = new Color(0.25f, 0.8f, 0.9f);
        Backend active;
        NativeArray<Boid> previous, next;
        NativeArray<float4x4> cpuPoses;
        NativeParallelMultiHashMap<int2, int> cells;
        Transform[] objects;
        Matrix4x4[] drawMatrices;
        protected override string Mode => active.ToString();

        struct Boid
        {
            internal float2 position, velocity;
        }

        protected override void Setup()
        {
            active = backend;
            previous = new NativeArray<Boid>(count, Allocator.Persistent);
            next = new NativeArray<Boid>(count, Allocator.Persistent);
            cells = new NativeParallelMultiHashMap<int2, int>(count, Allocator.Persistent);
            var random = new Unity.Mathematics.Random(427);
            for (int i = 0; i < count; i++)
                previous[i] = new Boid { position = random.NextFloat2(-48, 48), velocity = random.NextFloat2Direction() * 3 };

            if (active == Backend.BRG)
            {
                var colors = new NativeArray<float4>(count, Allocator.Temp);
                for (int i = 0; i < count; i++)
                {
                    var cc = random.NextFloat3(0.3f, 0.8f);
                    colors[i] = new float4(cc.x, cc.y, cc.z, 1);
                }
                CreateBatch(colors);
                colors.Dispose();
                return;
            }
            cpuPoses = new NativeArray<float4x4>(count, Allocator.Persistent);
            if (active == Backend.DrawMeshInstanced)
            {
                drawMatrices = new Matrix4x4[1023];
                return;
            }
            objects = new Transform[count];
            var properties = new MaterialPropertyBlock();
            properties.SetVector("_TintOffset", Vector4.zero);
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("Boid", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.SetPropertyBlock(properties);
                objects[i] = go.transform;
                objects[i].localScale = new Vector3(0.25f, 0.18f, 0.72f);
            }
        }

        protected override void Step()
        {
            cells.Clear();
            var grid = new FillGrid { boids = previous, cells = cells.AsParallelWriter() }.Schedule(count, 64);
            var poses = active == Backend.BRG ? Batch.BeginPoses(count) : cpuPoses;
            new Flock { previous = previous, next = next, cells = cells, poses = poses }.Schedule(count, 64, grid).Complete();
            (previous, next) = (next, previous);
            if (active == Backend.BRG)
            {
                Batch.EndPoses(count);
                return;
            }
            for (int i = 0; i < count; i++)
            {
                Matrix4x4 matrix = cpuPoses[i];
                if (active == Backend.MeshRenderer)
                    objects[i].SetPositionAndRotation(matrix.GetColumn(3), matrix.rotation);
                else
                {
                    int local = i % drawMatrices.Length;
                    drawMatrices[local] = matrix;
                    if (local + 1 == drawMatrices.Length || i == count - 1)
                        Graphics.DrawMeshInstanced(mesh, 0, material, drawMatrices, local + 1, null, ShadowCastingMode.Off, false);
                }
            }
        }

        protected override void Release()
        {
            if (previous.IsCreated) previous.Dispose();
            if (next.IsCreated) next.Dispose();
            if (cells.IsCreated) cells.Dispose();
            if (cpuPoses.IsCreated) cpuPoses.Dispose();
            if (objects != null)
                foreach (var bird in objects) if (bird) Destroy(bird.gameObject);
            objects = null;
        }

        [BurstCompile]
        struct FillGrid : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Boid> boids;
            public NativeParallelMultiHashMap<int2, int>.ParallelWriter cells;
            public void Execute(int i) => cells.Add((int2)math.floor(boids[i].position / 2), i);
        }

        [BurstCompile]
        struct Flock : IJobParallelFor
        {
            [ReadOnly] public NativeArray<Boid> previous;
            [ReadOnly] public NativeParallelMultiHashMap<int2, int> cells;
            [WriteOnly] public NativeArray<Boid> next;
            [WriteOnly] public NativeArray<float4x4> poses;

            public void Execute(int index)
            {
                var bird = previous[index];
                int2 cell = (int2)math.floor(bird.position / 2);
                float2 alignment = 0, cohesion = 0, separation = 0;
                int neighbors = 0;
                for (int z = -1; z <= 1; z++)
                    for (int x = -1; x <= 1; x++)
                    {
                        // 环形场地跨边界时也能查询另一侧的邻居。
                        int2 key = (cell + new int2(x, z) + 72) % 48 - 24;
                        if (!cells.TryGetFirstValue(key, out int j, out var iterator)) continue;
                        do
                        {
                            float2 offset = previous[j].position - bird.position;
                            offset -= 96 * math.round(offset / 96);
                            float d = math.lengthsq(offset);
                            if (d >= 4 || j == index) continue;
                            cohesion += offset;
                            alignment += previous[j].velocity;
                            separation -= offset / math.max(0.05f, d);
                            neighbors++;
                        } while (cells.TryGetNextValue(out j, ref iterator));
                    }
                if (neighbors > 0)
                {
                    float2 steer = (cohesion + alignment + separation * 3) / neighbors - bird.velocity;
                    bird.velocity = 3 * math.normalizesafe(bird.velocity + steer / 60, bird.velocity / 3);
                }
                bird.position += bird.velocity / 60;
                bird.position -= 96 * math.floor((bird.position + 48) / 96);
                next[index] = bird;
                poses[index] = float4x4.TRS(new float3(bird.position.x, 0, bird.position.y),
                    quaternion.RotateY(math.atan2(bird.velocity.x, bird.velocity.y)), new float3(0.25f, 0.18f, 0.72f));
            }
        }
    }
}
