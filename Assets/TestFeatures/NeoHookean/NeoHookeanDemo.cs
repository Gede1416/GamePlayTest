using Unity.Core;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace NeoHookean
{
    public sealed class NeoHookeanDemo : MonoBehaviour
    {
        [SerializeField] Shader gridShader;
        [SerializeField] Camera view;
        [SerializeField, Tooltip("指定后使用 GPU 求解和单格实例化，留空使用 DOTS 求解")] ComputeShader gpuSimulation;
        [SerializeField, Tooltip("生成格数。X 为长度，Y 为高度，Z 为宽度，每轴 1～64 格，重新启用时生效")]
        Vector3Int gridSize = new Vector3Int(16, 6, 6);
        [SerializeField, Tooltip("每格边长，单位为 Unity 本地单位，最小 0.1，重新启用时生效")]
        float cellSize = 0.25f;
        [SerializeField, Tooltip("手动模式下按住鼠标左键拖动一格，M 切换自动演示")] bool manualMode;
        [SerializeField, Range(0f, 0.2f), Tooltip("项目重力的倍率。软梁默认使用十分之一重力")] float gravityScale = 0.1f;
        float diagonal;
        Vector2 viewExtents;
        World world;
        NeoHookeanSystem solver;
        LoadInput input;
        GpuSoftBody gpu;
        Entity body;
        Mesh surface;
        Material material;
        InstancedGrid instances;
        int[] surfaceNodes;
        Vector3[] vertices;
        int[] triangles;
        Color32[] highlights;
        int selectedQuad;
        Vector3 pressOrigin;
        float cycleTime;
        bool paused;

        void OnValidate()
        {
            gridSize.Clamp(Vector3Int.one, Vector3Int.one * 64);
            cellSize = Mathf.Max(0.1f, cellSize);
        }

        void OnEnable()
        {
            world = new World("Neo-Hookean");
            var specimen = new Specimen(gridSize, cellSize);
            Vector3 size = specimen.Size;
            diagonal = size.magnitude;
            body = specimen.Create(world.EntityManager);
            surface = new Mesh { name = "Neo-Hookean Surface" };
            surface.MarkDynamic();
            surfaceNodes = specimen.BuildSurface(surface);
            vertices = new Vector3[surfaceNodes.Length];
            triangles = surface.triangles;
            selectedQuad = -1;
            input = new LoadInput { Selected = new int4(-1) };
            cycleTime = 0f;
            material = new Material(gridShader);
            if (gpuSimulation && SystemInfo.supportsInstancing && SystemInfo.supportsComputeShaders)
            {
                var manager = world.EntityManager;
                gpu = new GpuSoftBody(gpuSimulation, specimen, manager.GetBuffer<Node>(body, true),
                    manager.GetBuffer<Tetrahedron>(body, true));
                instances = new InstancedGrid(surface, triangles, surfaceNodes, gpu.Points, material, gameObject.layer);
            }
            else
            {
                if (gpuSimulation) Debug.LogWarning("设备不支持计算着色器或实例化，改用 DOTS 求解和普通网格。", this);
                solver = world.GetOrCreateSystemManaged<NeoHookeanSystem>();
                highlights = new Color32[vertices.Length];
                surface.colors32 = highlights;
            }
            // 按拉伸后的长度和截面对角线取景，给扭转和下垂留出空间。
            float halfLength = size.x * 1.35f * 0.5f;
            float radius = new Vector2(size.y, size.z).magnitude * 0.5f;
            Vector3 axis = view.transform.InverseTransformDirection(transform.right);
            viewExtents.x = Mathf.Max(3.7f, (Mathf.Abs(axis.x) * halfLength + radius) * 1.1f);
            viewExtents.y = Mathf.Max(instances != null ? 2.8f : 2.35f, (Mathf.Abs(axis.y) * halfLength + radius) * 1.25f);
            view.transform.position = transform.TransformPoint(Vector3.right * halfLength)
                - view.transform.forward * Mathf.Max(10f, diagonal * 2f);
            paused = false;
        }

        void FixedUpdate()
        {
            if (paused) return;
            input.Manual = manualMode;
            input.Gravity = transform.InverseTransformDirection(Physics.gravity) * gravityScale;
            if (gpu != null)
            {
                cycleTime = gpu.Step(Time.fixedDeltaTime, input, 1f, 3f);
                return;
            }
            solver.Control = input;
            world.SetTime(new TimeData(Time.fixedTimeAsDouble, Time.fixedDeltaTime));
            solver.Update();
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Space)) paused = !paused;
            if (Input.GetKeyDown(KeyCode.M)) manualMode = !manualMode;
            if (!manualMode || paused || !Input.GetMouseButton(0))
            {
                ReleaseQuad();
                return;
            }

            DragQuad(view.ScreenPointToRay(Input.mousePosition), Input.GetMouseButtonDown(0));
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) ReleaseQuad();
        }

        void LateUpdate()
        {
            view.orthographicSize = Mathf.Max(viewExtents.y, viewExtents.x / view.aspect);
            if (instances != null)
            {
                instances.Draw(transform, selectedQuad, diagonal);
                return;
            }
            var manager = world.EntityManager;
            var nodes = manager.GetBuffer<Node>(body, true);
            cycleTime = manager.GetComponentData<LoadCycle>(body).Time;
            for (int i = 0; i < vertices.Length; i++)
                vertices[i] = nodes[surfaceNodes[i]].Position;
            surface.vertices = vertices;
            surface.RecalculateNormals();
            surface.RecalculateBounds();
            Graphics.DrawMesh(surface, transform.localToWorldMatrix, material, gameObject.layer);
        }

        void OnGUI()
        {
            string phase = manualMode ? "Manual    /    Left-drag a grid cell" :
                cycleTime < LoadCycle.Ramp ? "Stretch + twist" :
                cycleTime < LoadCycle.Release ? "Hold" : "Free recovery";
            GUI.Label(new Rect(22, 16, 400, 28), gpu != null
                ? "<b>Neo-Hookean</b>    /    GPU Compute    +    Tetrahedral FEM"
                : "<b>Neo-Hookean</b>    /    DOTS    +    Tetrahedral FEM");
            GUI.Label(new Rect(22, 40, 280, 28), phase);
            if (instances != null) GUI.Label(new Rect(22, 64, 340, 28), instances.Label);
            GUI.Label(new Rect(22, Screen.height - 42, 340, 28),
                (manualMode ? "[M]  Auto" : "[M]  Manual") + (paused ? "      [Space]  Resume" : "      [Space]  Pause"));
        }

        void OnDisable()
        {
            if (world.IsCreated) world.Dispose();
            instances?.Dispose();
            instances = null;
            gpu?.Dispose();
            gpu = null;
            Destroy(surface);
            Destroy(material);
        }

        void DragQuad(Ray ray, bool pressed)
        {
            // 正交相机的射线平行，起点之差就是平行于屏幕的拖动位移。
            Vector3 origin = transform.InverseTransformPoint(ray.origin);
            if (pressed)
            {
                ReleaseQuad();
                gpu?.ReadSurface(surfaceNodes, vertices);
                selectedQuad = PickQuad(origin, transform.InverseTransformVector(ray.direction));
                if (selectedQuad < 0) return;

                pressOrigin = origin;
                var nodes = gpu == null ? world.EntityManager.GetBuffer<Node>(body) : default;
                // Face 每格生成两个三角形 (a,b,c)、(a,c,d)。
                for (int i = 0; i < 4; i++)
                {
                    int vertex = triangles[selectedQuad + (i == 3 ? 5 : i)];
                    int index = surfaceNodes[vertex];
                    input.Selected[i] = index;
                    if (gpu != null) continue;
                    nodes.ElementAt(index).GripOrigin = nodes[index].Position;
                    highlights[vertex] = new Color32(255, 0, 0, 0);
                }
                if (instances == null) surface.colors32 = highlights;
            }
            if (selectedQuad >= 0) input.Offset = origin - pressOrigin;
        }

        int PickQuad(Vector3 origin, Vector3 direction)
        {
            // 对当前绘制的三角形做射线求交，只保留最靠近相机的正面。
            float closest = float.PositiveInfinity;
            int quad = -1;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector3 a = vertices[triangles[i]];
                Vector3 ab = vertices[triangles[i + 1]] - a;
                Vector3 ac = vertices[triangles[i + 2]] - a;
                Vector3 p = Vector3.Cross(direction, ac);
                float det = Vector3.Dot(ab, p);
                if (det <= 1e-7f) continue;
                Vector3 fromA = origin - a;
                float u = Vector3.Dot(fromA, p);
                if (u < 0f || u > det) continue;
                Vector3 q = Vector3.Cross(fromA, ab);
                float v = Vector3.Dot(direction, q);
                if (v < 0f || u + v > det) continue;
                float distance = Vector3.Dot(ac, q) / det;
                if (distance < 0f || distance >= closest) continue;
                closest = distance;
                quad = i - i % 6;
            }
            return quad;
        }

        void ReleaseQuad()
        {
            if (selectedQuad < 0) return;
            selectedQuad = -1;
            input.Selected = new int4(-1);
            if (instances != null) return;
            System.Array.Clear(highlights, 0, highlights.Length);
            surface.colors32 = highlights;
        }
    }
}
