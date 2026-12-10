using System.Collections.Generic;
using System.Diagnostics;
using Unity.Collections;
using Unity.Mathematics;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;

namespace DotsInstancing
{
    public abstract class InstancingScene : MonoBehaviour
    {
        [SerializeField] RenderPipelineAsset pipeline;
        [SerializeField] protected Mesh mesh;
        [SerializeField] protected Material material;
        [SerializeField, Min(1)] int instanceCount = 4000;
        protected int count { get; private set; }
        RenderPipelineAsset previous;
        ProfilerRecorder draws;
        long renderStart;
        double renderMs;
        internal InstanceBatch Batch { get; private set; }
        protected virtual string Mode => "BRG";

        void OnEnable()
        {
            previous = QualitySettings.renderPipeline;
            QualitySettings.renderPipeline = pipeline;
            count = Mathf.Max(1, instanceCount);
            draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            RenderPipelineManager.beginContextRendering += BeginRender;
            RenderPipelineManager.endContextRendering += EndRender;
            Setup();
        }

        void Update()
        {
            Batch?.BeginFrame();
            Step();
        }

        void OnGUI()
        {
            string memory = Batch == null ? "" : $"   Buffer {Batch.CapacityBytes:N0} B   Pose writes {Batch.WrittenBytes:N0} B/frame";
            string calls = draws.Valid ? draws.LastValue.ToString() : "n/a";
            GUI.Box(new Rect(10, 10, 630, 52), $"{Mode}   {count:N0} instances{memory}\nFrame draw calls: {calls}   Camera render (main thread): {renderMs:F2} ms");
        }

        void OnDisable()
        {
            RenderPipelineManager.beginContextRendering -= BeginRender;
            RenderPipelineManager.endContextRendering -= EndRender;
            Release();
            Batch?.Dispose();
            Batch = null;
            draws.Dispose();
            QualitySettings.renderPipeline = previous;
        }

        void BeginRender(ScriptableRenderContext context, List<Camera> cameras)
        {
            renderStart = Stopwatch.GetTimestamp();
        }

        void EndRender(ScriptableRenderContext context, List<Camera> cameras)
        {
            foreach (var camera in cameras)
                if (camera.cameraType == CameraType.Game)
                {
                    renderMs = (Stopwatch.GetTimestamp() - renderStart) * 1000.0 / Stopwatch.Frequency;
                    break;
                }
        }

        protected void CreateBatch(NativeArray<float4> colors)
        {
            Batch = new InstanceBatch(mesh, material, colors);
        }

        protected abstract void Setup();
        protected virtual void Step() { }
        protected virtual void Release() { }
    }
}
