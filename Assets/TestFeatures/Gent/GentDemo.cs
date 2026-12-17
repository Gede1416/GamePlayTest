using NeoHookean;
using Unity.Entities;
using Unity.Jobs;
using UnityEngine;

namespace Gent
{
    public sealed class GentDemo : MonoBehaviour
    {
        [SerializeField] Shader gridShader;
        [SerializeField] Camera view;
        [SerializeField, Range(1f, 8f), Tooltip("Gent 伸长极限参数，越小越早出现应变硬化")]
        float jm = 3f;
        [SerializeField, Range(MinRadius, MaxRadius), Tooltip("影响半径，按未形变模型的本地单位计算")]
        float radius = 1f;
        [SerializeField, Range(0f, 1f), Tooltip("按压和拉扯力度")]
        float strength = 0.65f;

        const float MinRadius = 0.4f, MaxRadius = 1.75f;
        const int CenterPin = 1 << 12;
        const int LeftPins = (1 << 0) | (1 << 5) | (1 << 10) | (1 << 15) | (1 << 20);
        const int PanelWidth = 236, PanelHeight = 544;

        World world;
        GentStep step;
        Mesh surface;
        Material material;
        int[] surfaceNodes, triangles;
        Vector3[] vertices;
        Color32[] colors;
        Vector3 pivot, normal, pressOrigin, lastMouse;
        Quaternion initialRotation;
        bool hovering, dragging, rotating;
        float uiScale;

        void OnEnable()
        {
            world = new World("Gent");
            var manager = world.EntityManager;
            int cells = GentStep.Samples - 1;
            var specimen = new Specimen(new Vector3Int(cells, cells, 7), 0.25f);
            var body = specimen.Create(manager);
            step = new GentStep
            {
                Nodes = manager.GetBuffer<Node>(body),
                Elements = manager.GetBuffer<Tetrahedron>(body, true),
                Pins = CenterPin
            };
            pivot = Vector3.right * (specimen.Size.x * 0.5f);
            initialRotation = transform.rotation;
            surface = new Mesh { name = "Gent Surface" };
            surface.MarkDynamic();
            surfaceNodes = specimen.BuildSurface(surface);
            triangles = surface.triangles;
            vertices = new Vector3[surfaceNodes.Length];
            colors = new Color32[vertices.Length];
            material = new Material(gridShader);
            UpdateSurface();
        }

        void FixedUpdate()
        {
            step.DeltaTime = Time.fixedDeltaTime;
            step.Jm = jm;
            step.Radius = radius;
            step.Strength = dragging ? strength : 0f;
            step.Run();
        }

        void Update()
        {
            // 将模型放在面板右侧可用视口的中心，给旋转和形变留出空间。
            uiScale = Mathf.Min(1.25f, Mathf.Min(Screen.height / 580f, Screen.width / 820f));
            float inset = (PanelWidth + 32) * uiScale / Screen.height;
            view.orthographicSize = Mathf.Max(3.1f, 3.1f / (view.aspect - inset));
            view.transform.position = transform.position - view.transform.forward * 10f
                - view.transform.right * (inset * view.orthographicSize);

            if (Input.GetKeyDown(KeyCode.R)) ResetView();

            Vector3 mouse = Input.mousePosition;
            if (!Input.GetMouseButton(0)) dragging = false;
            if (!Input.GetMouseButton(1)) rotating = false;
            hovering = false;
            if (!dragging && !rotating && mouse.x < (PanelWidth + 32) * uiScale) return;

            if (!dragging && Input.GetMouseButtonDown(1))
            {
                rotating = true;
                lastMouse = mouse;
            }
            if (rotating)
            {
                Vector3 delta = (mouse - lastMouse) * (200f / Screen.height);
                transform.Rotate(view.transform.up, -delta.x, Space.World);
                transform.Rotate(view.transform.right, delta.y, Space.World);
                lastMouse = mouse;
                return;
            }

            radius = Mathf.Clamp(radius + Input.mouseScrollDelta.y * 0.1f, MinRadius, MaxRadius);
            Ray ray = view.ScreenPointToRay(mouse);
            Vector3 origin = transform.InverseTransformPoint(ray.origin);
            if (!dragging)
            {
                hovering = PickSurface(origin, transform.InverseTransformDirection(ray.direction));
                if (!hovering || !Input.GetMouseButtonDown(0)) return;
                dragging = true;
                pressOrigin = origin;
                for (int i = 0; i < step.Nodes.Length; i++)
                {
                    ref Node node = ref step.Nodes.ElementAt(i);
                    node.GripOrigin = node.Position;
                }
            }

            // 正交射线的起点差对应屏幕平面位移，深度方向沿按下时的表面法线。
            bool pull = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            step.Offset = Vector3.ClampMagnitude(origin - pressOrigin + normal * (pull ? 0.7f : -0.7f), 1.6f);
        }

        void LateUpdate()
        {
            UpdateSurface();
            Graphics.DrawMesh(surface, transform.localToWorldMatrix, material, gameObject.layer);
        }

        void OnGUI()
        {
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));
            GUI.BeginGroup(new Rect(16, (Screen.height / uiScale - PanelHeight) * 0.5f, PanelWidth, PanelHeight));
            DrawPanel();
            GUI.EndGroup();
            GUI.matrix = matrix;
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) dragging = rotating = hovering = false;
        }

        void OnDisable()
        {
            dragging = rotating = hovering = false;
            if (world != null && world.IsCreated) world.Dispose();
            Destroy(surface);
            Destroy(material);
        }

        void ResetView()
        {
            ResetBody(step.Pins);
            transform.rotation = initialRotation;
        }

        void ResetBody(int pins)
        {
            dragging = rotating = hovering = false;
            step.Pins = pins;
            for (int i = 0; i < step.Nodes.Length; i++)
            {
                ref Node node = ref step.Nodes.ElementAt(i);
                node.Position = node.Rest;
                node.Velocity = node.Force = default;
            }
        }

        // 对形变后的表面取最近正面交点，用重心坐标映射回材料空间。
        bool PickSurface(Vector3 origin, Vector3 direction)
        {
            float closest = float.PositiveInfinity;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                Vector3 ab = vertices[b] - vertices[a];
                Vector3 ac = vertices[c] - vertices[a];
                Vector3 p = Vector3.Cross(direction, ac);
                float det = Vector3.Dot(ab, p);
                if (det <= 1e-7f) continue;
                Vector3 fromA = origin - vertices[a];
                float u = Vector3.Dot(fromA, p) / det;
                if (u < 0f || u > 1f) continue;
                Vector3 q = Vector3.Cross(fromA, ab);
                float v = Vector3.Dot(direction, q) / det;
                if (v < 0f || u + v > 1f) continue;
                float distance = Vector3.Dot(ac, q) / det;
                if (distance < 0f || distance >= closest) continue;
                closest = distance;
                normal = Vector3.Cross(ab, ac).normalized;
                step.Center = step.Nodes[surfaceNodes[a]].Rest * (1f - u - v)
                    + step.Nodes[surfaceNodes[b]].Rest * u + step.Nodes[surfaceNodes[c]].Rest * v;
            }
            return closest < float.PositiveInfinity;
        }

        void UpdateSurface()
        {
            for (int i = 0; i < vertices.Length; i++)
            {
                int index = surfaceNodes[i];
                var node = step.Nodes[index];
                vertices[i] = (Vector3)node.Position - pivot;
                bool pinned = GentStep.IsPinned(step.Pins, index);
                float weight = !pinned && (dragging || hovering) ? GentStep.Weight(node.Rest, step.Center, radius) : 0f;
                colors[i] = new Color32((byte)(weight * 255), (byte)(pinned ? 255 : 0), 0, 255);
            }
            surface.vertices = vertices;
            surface.colors32 = colors;
            surface.RecalculateNormals();
            surface.RecalculateBounds();
        }

        void DrawPanel()
        {
            GUI.color = new Color32(22, 36, 55, 255);
            GUI.DrawTexture(new Rect(0, 0, PanelWidth, PanelHeight), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(18, 12, 210, 34), "<size=22><b>Gent</b></size>     <color=#77DED4>SOFT BODY</color>");
            GUI.Label(new Rect(18, 52, 202, 22), "<b>Fixed regions</b>    <color=#FFC175>1 = pinned</color>");
            if (GUI.Button(new Rect(18, 79, 97, 26), "Center")) ResetBody(CenterPin);
            if (GUI.Button(new Rect(121, 79, 97, 26), "Left edge")) ResetBody(LeftPins);
            for (int i = 0; i < GentStep.Side * GentStep.Side; i++)
            {
                int bit = 1 << i;
                bool pinned = (step.Pins & bit) != 0;
                Rect rect = new Rect(18 + i % GentStep.Side * 41, 113 + i / GentStep.Side * 32, 36, 28);
                GUI.backgroundColor = pinned ? new Color(1.8f, 1f, 0.35f) : new Color(0.48f, 0.68f, 0.85f);
                if (GUI.Button(rect, pinned ? "1" : "0") && step.Pins != bit)
                    ResetBody(step.Pins ^ bit);
            }
            GUI.backgroundColor = Color.white;
            GUI.Label(new Rect(18, 282, 200, 22), $"<b>Radius</b>     {radius:F2}");
            radius = GUI.HorizontalSlider(new Rect(18, 309, 200, 18), radius, MinRadius, MaxRadius);
            GUI.Label(new Rect(18, 335, 200, 22), $"<b>Strength</b>     {strength * 100f:F0}%");
            strength = GUI.HorizontalSlider(new Rect(18, 362, 200, 18), strength, 0f, 1f);
            GUI.Label(new Rect(18, 395, 94, 94), "<color=#77DED4>Left drag\nShift + left\nRight drag\nWheel</color>");
            GUI.Label(new Rect(116, 395, 110, 94), "Press + move\nPull + move\nRotate\nRadius");
            if (GUI.Button(new Rect(18, 496, 200, 30), "Reset    [R]")) ResetView();
        }
    }
}
