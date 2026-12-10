using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace FlowFieldTest
{
    internal sealed class GpuFlowFields : IDisposable
    {
        private readonly ComputeBuffer walls, goals, fields;
        private readonly CommandBuffer commands;
        private AsyncGPUReadbackRequest request;
        internal bool Pending { get; private set; }

        internal GpuFlowFields(ComputeShader shader, int groups)
        {
            int kernel = shader.FindKernel("BuildField");
            walls = new ComputeBuffer(FlowGrid.Cells, sizeof(int));
            goals = new ComputeBuffer(groups, sizeof(int));
            fields = new ComputeBuffer(FlowGrid.Cells * groups, sizeof(int));
            commands = new CommandBuffer { name = "FlowField rebuild" };
            commands.BeginSample("FlowField.GPU.Build");
            commands.SetComputeBufferParam(shader, kernel, "Walls", walls);
            commands.SetComputeBufferParam(shader, kernel, "Goals", goals);
            commands.SetComputeBufferParam(shader, kernel, "Fields", fields);
            commands.DispatchCompute(shader, kernel, groups, 1, 1);
            commands.EndSample("FlowField.GPU.Build");
        }

        internal void Submit(int[] occupancy, int[] targets)
        {
            walls.SetData(occupancy);
            goals.SetData(targets);
            Graphics.ExecuteCommandBuffer(commands);
            request = AsyncGPUReadback.Request(fields);
            Pending = true;
        }

        internal bool TryReceive(int[] destination, out bool failed)
        {
            failed = false;
            if (!Pending || !request.done) return false;
            Pending = false;
            failed = request.hasError;
            if (!failed) request.GetData<int>().CopyTo(destination);
            return true;
        }

        public void Dispose()
        {
            // 仅在换档或退出时等待，常规更新始终异步。
            if (Pending) request.WaitForCompletion();
            commands.Release();
            fields.Release();
            goals.Release();
            walls.Release();
        }
    }
}
