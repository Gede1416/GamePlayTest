using Unity.Collections;
using Unity.Mathematics;

namespace DotsInstancing
{
    public sealed class StaticMassScene : InstancingScene
    {
        protected override void Setup()
        {
            var random = new Random(427);
            var colors = new NativeArray<float4>(count, Allocator.Temp);
            for (int i = 0; i < count; i++)
                colors[i] = new float4(random.NextFloat3(0.2f, 1f), 1);
            CreateBatch(colors);
            colors.Dispose();
            var poses = Batch.BeginPoses(count);
            int width = (int)math.ceil(math.sqrt(count));
            for (int i = 0; i < count; i++)
            {
                float3 p = new float3(i % width - width * 0.5f, 0, i / width - width * 0.5f);
                poses[i] = float4x4.TRS(p, quaternion.RotateY(random.NextFloat(0, 6.28f)), new float3(random.NextFloat(0.4f, 0.8f)));
            }
            Batch.EndPoses(count);
        }
    }
}
