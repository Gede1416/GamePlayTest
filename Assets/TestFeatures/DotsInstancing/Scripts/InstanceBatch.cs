using System;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("ElementGridTest")]

namespace DotsInstancing
{
    // 一个批次共享一张网格和一块缓冲区，矩阵与颜色各自连续存放。
    internal sealed class InstanceBatch : IDisposable
    {
        readonly int count;
        readonly BatchRendererGroup group;
        readonly GraphicsBuffer buffer;
        readonly BatchID batch;
        readonly BatchMeshID meshId;
        readonly BatchMaterialID materialId;
        internal int CapacityBytes { get; }
        internal int WrittenBytes { get; private set; }

        internal InstanceBatch(Mesh mesh, Material material, NativeArray<float4> colors)
        {
            if (BatchRendererGroup.BufferTarget != BatchBufferTarget.RawBuffer)
                throw new NotSupportedException("此测试场需要支持 BRG RawBuffer 的图形后端，例如 Windows D3D11。");

            count = colors.Length;
            int colorOffset = (1 + count) * 64;
            CapacityBytes = colorOffset + count * 16;
            buffer = new GraphicsBuffer(GraphicsBuffer.Target.Raw, GraphicsBuffer.UsageFlags.LockBufferForWrite, CapacityBytes / 4, 4);
            var header = buffer.LockBufferForWrite<float4x4>(0, 1);
            header[0] = default;
            buffer.UnlockBufferAfterWrite<float4x4>(1);
            var tint = buffer.LockBufferForWrite<float4>(colorOffset / 16, count);
            tint.CopyFrom(colors);
            buffer.UnlockBufferAfterWrite<float4>(count);

            group = new BatchRendererGroup(Cull, IntPtr.Zero);
            group.SetGlobalBounds(new Bounds(Vector3.zero, Vector3.one * 10000));
            meshId = group.RegisterMesh(mesh);
            materialId = group.RegisterMaterial(material);
            var metadata = new NativeArray<MetadataValue>(2, Allocator.Temp);
            metadata[0] = Property("_Pose", 64);
            metadata[1] = Property("_Tint", colorOffset);
            batch = group.AddBatch(metadata, buffer.bufferHandle);
            metadata.Dispose();
        }

        internal NativeArray<float4x4> BeginPoses(int length)
        {
            return buffer.LockBufferForWrite<float4x4>(1, length);
        }

        internal void EndPoses(int length)
        {
            buffer.UnlockBufferAfterWrite<float4x4>(length);
            WrittenBytes = length * 64;
        }

        internal void BeginFrame() => WrittenBytes = 0;

        internal void WriteColors(NativeArray<float4> colors)
        {
            int offset = (1 + count) * 4;
            var target = buffer.LockBufferForWrite<float4>(offset, count);
            target.CopyFrom(colors);
            buffer.UnlockBufferAfterWrite<float4>(count);
        }

        public void Dispose()
        {
            group.Dispose();
            buffer.Dispose();
        }

        static MetadataValue Property(string name, int offset) => new MetadataValue
        {
            NameID = Shader.PropertyToID(name),
            Value = 0x80000000u | (uint)offset
        };

        // 固定全景压力测试，每个视图提交全部实例，使三种场景的提交量可复现。
        unsafe JobHandle Cull(BatchRendererGroup unused, BatchCullingContext context, BatchCullingOutput output, IntPtr user)
        {
            var commands = (BatchCullingOutputDrawCommands*)output.drawCommands.GetUnsafePtr();
            *commands = default;
            commands->drawCommands = (BatchDrawCommand*)UnsafeUtility.Malloc(sizeof(BatchDrawCommand), 16, Allocator.TempJob);
            commands->drawRanges = (BatchDrawRange*)UnsafeUtility.Malloc(sizeof(BatchDrawRange), 16, Allocator.TempJob);
            commands->visibleInstances = (int*)UnsafeUtility.Malloc(count * sizeof(int), 16, Allocator.TempJob);
            commands->drawCommandCount = commands->drawRangeCount = 1;
            commands->visibleInstanceCount = count;
            for (int i = 0; i < count; i++) commands->visibleInstances[i] = i;
            commands->drawCommands[0] = new BatchDrawCommand
            {
                batchID = batch, meshID = meshId, materialID = materialId,
                visibleCount = (uint)count, splitVisibilityMask = 0xff
            };
            commands->drawRanges[0] = new BatchDrawRange
            {
                drawCommandsCount = 1,
                filterSettings = new BatchFilterSettings { renderingLayerMask = uint.MaxValue }
            };
            return default;
        }
    }
}
