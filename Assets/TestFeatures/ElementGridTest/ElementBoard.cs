using DotsInstancing;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace ElementGrid
{
    public sealed class ElementBoard : MonoBehaviour
    {
        [SerializeField, Tooltip("留空则随机生成 32 × 24 棋盘")] ElementMap initialMap;
        [SerializeField] Camera boardCamera;
        [SerializeField] RenderPipelineAsset pipeline;
        [SerializeField] Mesh mesh;
        [SerializeField] Material material;

        const float StepTime = 0.25f;
        internal static readonly string[] Names = { "水", "火", "木", "风", "电" };
        static readonly Color[] Palette = { new Color(0.08f, 0.35f, 1), Color.red, Color.green, Color.yellow, new Color(0.7f, 0.1f, 1) };
        readonly string[] modes = { "分层", "混合", "单独" };
        World world;
        Unity.Entities.Entity entity;
        NativeArray<Tile> next;
        NativeArray<float4> colors;
        InstanceBatch batch;
        RenderPipelineAsset previous;
        int width, height, tick, mode, attribute;
        float elapsed, delta = 10;
        bool running, selected, dragging;
        Vector2Int first, last;
        float PanelWidth => Mathf.Min(232, Screen.width * 0.42f);
        DynamicBuffer<Tile> Tiles => world.EntityManager.GetBuffer<Tile>(entity);

        void OnEnable()
        {
            previous = QualitySettings.renderPipeline;
            QualitySettings.renderPipeline = pipeline;
            width = initialMap ? initialMap.width : 32;
            height = initialMap ? initialMap.height : 24;
            world = new World("五属性棋盘");
            entity = world.EntityManager.CreateEntity();
            world.EntityManager.AddBuffer<Tile>(entity).ResizeUninitialized(width * height);
            next = new NativeArray<Tile>(width * height, Allocator.Persistent);
            colors = new NativeArray<float4>(next.Length * 5, Allocator.Persistent);
            ResetBoard(true);
            batch = new InstanceBatch(mesh, material, colors);
            var poses = batch.BeginPoses(colors.Length);
            for (int i = 0; i < poses.Length; i++)
            {
                int cell = i / 5;
                float x = cell % width + 0.025f + (i % 5 + 0.5f) * 0.19f;
                poses[i] = float4x4.TRS(new float3(x, 0, cell / width + 0.5f),
                    quaternion.identity, new float3(0.19f, 0.04f, 0.95f));
            }
            batch.EndPoses(colors.Length);
            FitCamera();
        }

        void OnDisable()
        {
            batch?.Dispose();
            batch = null;
            if (colors.IsCreated) colors.Dispose();
            if (next.IsCreated) next.Dispose();
            // 退出播放时 Entities 也可能已经统一释放了这个 World。
            if (world != null && world.IsCreated) world.Dispose();
            world = null;
            dragging = selected = running = false;
            QualitySettings.renderPipeline = previous;
        }

        void Update()
        {
            FitCamera();
            Vector3 mouse = Input.mousePosition;
            if (Input.GetMouseButtonDown(0) && boardCamera.pixelRect.Contains(mouse))
            {
                var cell = MouseCell(mouse);
                if (cell.x >= 0 && cell.x < width && cell.y >= 0 && cell.y < height)
                {
                    first = last = cell;
                    selected = dragging = true;
                }
            }
            if (dragging)
            {
                var cell = MouseCell(mouse);
                last = new Vector2Int(Mathf.Clamp(cell.x, 0, width - 1), Mathf.Clamp(cell.y, 0, height - 1));
                if (!Input.GetMouseButton(0)) dragging = false;
            }
            if (!running) return;
            elapsed += Time.deltaTime;
            while (elapsed >= StepTime)
            {
                elapsed -= StepTime;
                Step();
            }
        }

        void OnGUI()
        {
            GUILayout.BeginArea(new Rect(0, 0, PanelWidth, Screen.height), GUI.skin.box);
            GUILayout.Label($"五属性棋盘  {width} × {height}   步 {tick}");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(running ? "暂停" : "运行")) running = !running;
            if (GUILayout.Button("单步")) { running = false; Step(); }
            GUILayout.EndHorizontal();
            if (GUILayout.Button("重新随机")) ResetBoard(false);
            if (initialMap && GUILayout.Button("恢复地图初值")) ResetBoard(true);
            int newMode = GUILayout.Toolbar(mode, modes);
            int newAttr = GUILayout.Toolbar(attribute, Names);
            if (mode != newMode || attribute != newAttr)
            {
                mode = newMode;
                attribute = newAttr;
                RefreshColors();
            }
            GUILayout.Label("拖动框选地块，再调整所选属性");
            delta = Mathf.Round(GUILayout.HorizontalSlider(delta, -50, 50));
            GUI.enabled = selected;
            if (GUILayout.Button($"对选区的{Names[attribute]}应用 {delta:+0;-0;0}")) EditSelection();
            GUI.enabled = true;
            if (selected)
            {
                GUILayout.Label($"({first.x},{first.y}) → ({last.x},{last.y})");
                var t = Tiles[last.y * width + last.x];
                for (int k = 0; k < 5; k++) GUILayout.Label($"{Names[k]}   {t.Value(k):0.##}");
            }
            GUILayout.EndArea();
            if (selected) DrawSelection();
        }

        void FitCamera()
        {
            float left = PanelWidth / Mathf.Max(1, Screen.width);
            boardCamera.rect = new Rect(left, 0, 1 - left, 1);
            boardCamera.orthographicSize = Mathf.Max(height, width / boardCamera.aspect) * 0.53f;
            boardCamera.transform.position = new Vector3(width * 0.5f, 50, height * 0.5f);
        }

        Vector2Int MouseCell(Vector3 mouse)
        {
            mouse.z = boardCamera.transform.position.y;
            Vector3 p = boardCamera.ScreenToWorldPoint(mouse);
            return new Vector2Int(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.z));
        }

        void DrawSelection()
        {
            Vector2Int lo = Vector2Int.Min(first, last), hi = Vector2Int.Max(first, last) + Vector2Int.one;
            Vector3 a = boardCamera.WorldToScreenPoint(new Vector3(lo.x, 0, hi.y));
            Vector3 b = boardCamera.WorldToScreenPoint(new Vector3(hi.x, 0, lo.y));
            float y = Screen.height - a.y;
            var tex = Texture2D.whiteTexture;
            GUI.DrawTexture(new Rect(a.x, y, b.x - a.x, 1), tex);
            GUI.DrawTexture(new Rect(a.x, Screen.height - b.y - 1, b.x - a.x, 1), tex);
            GUI.DrawTexture(new Rect(a.x, y, 1, a.y - b.y), tex);
            GUI.DrawTexture(new Rect(b.x - 1, y, 1, a.y - b.y), tex);
        }

        void ResetBoard(bool useMap)
        {
            var data = useMap && initialMap ? initialMap.tiles :
                ElementMap.Generate(width, height, (uint)UnityEngine.Random.Range(1, int.MaxValue));
            var tiles = Tiles;
            for (int i = 0; i < data.Length; i++) tiles[i] = data[i];
            tick = 0;
            elapsed = 0;
            running = false;
            RefreshColors();
        }

        void Step()
        {
            var tiles = Tiles.AsNativeArray();
            new SpreadJob { source = tiles, result = next, width = width, fireStep = tick % 2 == 0, react = true }.Schedule().Complete();
            tiles.CopyFrom(next);
            tick++;
            RefreshColors();
        }

        void EditSelection()
        {
            var tiles = Tiles;
            Vector2Int lo = Vector2Int.Min(first, last), hi = Vector2Int.Max(first, last);
            for (int y = lo.y; y <= hi.y; y++)
                for (int x = lo.x; x <= hi.x; x++)
                {
                    int i = y * width + x;
                    var tile = tiles[i];
                    tile.Set(attribute, tile.Value(attribute) + delta);
                    tiles[i] = tile;
                }
            RefreshColors();
        }

        internal static Color Tint(Tile tile, int k)
        {
            float value = tile.Value(k);
            return Palette[k] * (value / (value + 12));
        }

        void RefreshColors()
        {
            var tiles = Tiles;
            for (int i = 0; i < tiles.Length; i++)
            {
                var tile = tiles[i];
                Color mixed = Color.black;
                if (mode == 1)
                {
                    float total = tile.water + tile.fire + tile.wood + tile.wind + tile.charge;
                    for (int k = 0; k < 5; k++) mixed += Palette[k] * (tile.Value(k) / (12 + total));
                }
                for (int k = 0; k < 5; k++)
                {
                    Color c = mode == 1 ? mixed : Tint(tile, mode == 2 ? attribute : k);
                    colors[i * 5 + k] = new float4(c.r, c.g, c.b, 1);
                }
            }
            batch?.WriteColors(colors);
        }
    }
}
