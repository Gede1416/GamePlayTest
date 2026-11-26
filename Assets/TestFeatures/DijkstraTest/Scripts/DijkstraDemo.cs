using System;
using System.Threading.Tasks;
using UnityEngine;

namespace DijkstraTest
{
    public sealed class DijkstraDemo : MonoBehaviour
    {
        private const int Cols = 7, Rows = 5, Tile = 64;
        private static readonly Point StartCell = new Point(0, 2);
        private static readonly Point Goal = new Point(6, 2);
        private readonly int[,] map = new int[Cols, Rows];
        private Dijkstra search;
        private bool playing;
        private float nextStep;
        private TaskCompletionSource<bool> pendingDraw;
        private string status;
        private GUIStyle text, tile, title;

        private void Awake()
        {
            for (int x = 0; x < Cols; x++)
                for (int y = 0; y < Rows; y++)
                    map[x, y] = y == 2 && x > 0 && x < 6 ? 5 : 1;
            map[3, 1] = map[3, 0] = 0;
            Restart();
        }

        private void Update()
        {
            if (playing && Time.unscaledTime >= nextStep) Advance();
        }

        private void OnDestroy()
        {
            pendingDraw?.TrySetCanceled();
        }

        private void OnGUI()
        {
            if (text == null)
            {
                text = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
                title = new GUIStyle(text) { fontSize = 24, fontStyle = FontStyle.Bold };
                tile = new GUIStyle(text) { alignment = TextAnchor.MiddleCenter };
            }
            Matrix4x4 previous = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 830f, Screen.height / 460f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 830 * scale) / 2,
                (Screen.height - 460 * scale) / 2, 0), Quaternion.identity, Vector3.one * scale);
            Paint(new Rect(0, 0, 830, 460), new Color(0.07f, 0.10f, 0.14f));
            GUI.Label(new Rect(18, 10, 780, 40), "Dijkstra   /   加权网格寻路", title);
            for (int y = 0; y < Rows; y++)
                for (int x = 0; x < Cols; x++) DrawCell(x, y);
            GUI.Label(new Rect(490, 52, 320, 85),
                "四方向移动。进入普通格花费 1，进入泥地花费 5。起点代价为 0。", text);
            GUI.Label(new Rect(490, 136, 320, 80),
                "每次从最小堆取出累计代价最低的格，尝试更新邻格的代价和前驱。格中数字是从起点到该格的已知代价。", text);
            GUI.Label(new Rect(490, 228, 320, 78),
                "青色  待探索     蓝色  已确定\n橙色  当前格     绿色  回溯路径", text);
            GUI.Label(new Rect(490, 310, 320, 100), status, text);
            bool enabled = GUI.enabled;
            GUI.enabled = search.Status == Dijkstra.Phase.Search || search.Status == Dijkstra.Phase.Trace;
            if (GUI.Button(new Rect(18, 392, 136, 40), "下一步"))
            {
                playing = false;
                Advance();
            }
            if (GUI.Button(new Rect(165, 392, 136, 40), playing ? "暂停" : "自动演示"))
            {
                playing = !playing;
                nextStep = Time.unscaledTime;
            }
            GUI.enabled = enabled;
            if (GUI.Button(new Rect(312, 392, 148, 40), "重新搜索")) Restart();
            GUI.matrix = previous;
        }

        private void Restart()
        {
            playing = false;
            pendingDraw?.TrySetCanceled();
            pendingDraw = null;
            search = new Dijkstra(map, Goal, StartCell, Draw, WaitForNextStep);
            status = "起点已入堆。选择单步或自动演示。";
        }

        private async void Advance()
        {
            if (pendingDraw != null)
            {
                pendingDraw.TrySetResult(true);
                return;
            }
            try
            {
                await search.StartDijkstra();
            }
            catch (OperationCanceledException)
            {
                // 重新搜索或关闭场景时，结束旧的绘制等待。
            }
        }

        private Task WaitForNextStep()
        {
            nextStep = Time.unscaledTime + 0.5f;
            pendingDraw = new TaskCompletionSource<bool>();
            return pendingDraw.Task;
        }

        private void Draw(Dijkstra state)
        {
            Point p = state.Current;
            switch (state.Status)
            {
                case Dijkstra.Phase.Search:
                    status = $"扩展 ({p.x}, {p.y})，累计代价 {p.val}。";
                    break;
                case Dijkstra.Phase.Trace:
                    status = $"沿前驱回溯到 ({p.x}, {p.y})。";
                    break;
                case Dijkstra.Phase.Found:
                    status = $"最短路线共 {state.Route.Count - 1} 步，总成本 {state.CostAt(Goal.x, Goal.y)}。";
                    playing = false;
                    break;
                case Dijkstra.Phase.NoPath:
                    status = "候选格已用尽，终点不可达。";
                    playing = false;
                    break;
            }
        }

        private void DrawCell(int x, int y)
        {
            Rect rect = new Rect(18 + x * Tile, 55 + (Rows - 1 - y) * Tile, Tile - 2, Tile - 2);
            int weight = map[x, y];
            bool start = x == StartCell.x && y == StartCell.y;
            bool goal = x == Goal.x && y == Goal.y;
            string caption = start ? "起点" : goal ? "终点" : weight == 5 ? "泥地" : weight == 0 ? "墙" : "";
            Color color = weight == 0 ? Color.black : weight == 5 ?
                new Color(0.32f, 0.24f, 0.19f) : new Color(0.19f, 0.23f, 0.28f);
            Dijkstra.Mark mark = search.MarkAt(x, y);
            if (mark != Dijkstra.Mark.Unseen)
            {
                color = mark == Dijkstra.Mark.Open ? new Color(0.08f, 0.38f, 0.43f) : new Color(0.17f, 0.27f, 0.47f);
                Point current = search.Current;
                if (current != null && x == current.x && y == current.y) color = new Color(0.63f, 0.31f, 0.07f);
                if (mark == Dijkstra.Mark.Route) color = new Color(0.13f, 0.44f, 0.24f);
                caption += (caption.Length == 0 ? "" : "\n") + search.CostAt(x, y);
            }
            Paint(rect, color);
            GUI.Label(rect, caption, tile);
        }

        private static void Paint(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
