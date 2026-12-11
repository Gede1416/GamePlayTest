using UnityEditor;
using UnityEngine;

namespace ElementGrid.Editor
{
    [CustomEditor(typeof(ElementMap))]
    internal sealed class ElementMapEditor : UnityEditor.Editor
    {
        int width, height, seed = 1, channel;
        float brush = 20;

        void OnEnable()
        {
            var map = (ElementMap)target;
            width = map.width;
            height = map.height;
        }

        public override void OnInspectorGUI()
        {
            var map = (ElementMap)target;
            width = EditorGUILayout.IntSlider("列数", width, 1, 64);
            height = EditorGUILayout.IntSlider("行数", height, 1, 64);
            seed = EditorGUILayout.IntField("随机种子", seed);
            if (GUILayout.Button("按尺寸和种子重新生成"))
            {
                Undo.RecordObject(map, "重新生成棋盘");
                map.width = width;
                map.height = height;
                map.tiles = ElementMap.Generate(width, height, (uint)seed);
                EditorUtility.SetDirty(map);
            }
            channel = GUILayout.Toolbar(channel, ElementBoard.Names);
            brush = EditorGUILayout.Slider("笔刷数值", brush, 0, 100);
            EditorGUILayout.HelpBox("按住左键绘制当前属性。保存后，将地图拖到测试场景的 Initial Map。", MessageType.Info);
            float aspect = (float)map.width / map.height;
            Rect area = GUILayoutUtility.GetAspectRect(aspect, GUILayout.MaxHeight(420));
            float size = Mathf.Min(area.width / map.width, area.height / map.height);
            var grid = new Rect(area.x, area.y, size * map.width, size * map.height);
            var e = Event.current;
            if (e.button == 0 && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && grid.Contains(e.mousePosition))
            {
                int x = Mathf.FloorToInt((e.mousePosition.x - grid.x) / size);
                int y = map.height - 1 - Mathf.FloorToInt((e.mousePosition.y - grid.y) / size);
                Undo.RecordObject(map, "绘制地块");
                map.tiles[y * map.width + x].Set(channel, brush);
                EditorUtility.SetDirty(map);
                e.Use();
                Repaint();
            }
            if (e.type == EventType.Repaint)
                for (int y = 0; y < map.height; y++)
                    for (int x = 0; x < map.width; x++)
                    {
                        var tint = ElementBoard.Tint(map.tiles[y * map.width + x], channel);
                        tint.a = 1;
                        EditorGUI.DrawRect(new Rect(grid.x + x * size, grid.y + (map.height - 1 - y) * size,
                            Mathf.Max(1, size - 1), Mathf.Max(1, size - 1)), tint);
                    }
            if (GUILayout.Button("保存地图")) AssetDatabase.SaveAssetIfDirty(map);
        }
    }
}
