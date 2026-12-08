using System.Collections.Generic;
using UnityEngine;

namespace PhotoIdle
{
    /// <summary>
    /// 2:1 아이소메트릭 방의 칸 좌표. 칸 (c, r): c가 커지면 오른쪽 아래, r이 커지면 왼쪽 아래로 갑니다.
    /// 바닥 타일 하나는 32×16 픽셀 마름모(1 × 0.5 유닛)입니다.
    /// </summary>
    public class IsoRoom : MonoBehaviour
    {
        public const float HalfW = 0.5f;   // 16px
        public const float HalfH = 0.25f;  // 8px

        public int width = 12;
        public int height = 10;
        public Vector2 origin;

        bool[,] _blocked;

        static readonly Vector2Int[] Dirs =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(-1, -1), new Vector2Int(1, -1), new Vector2Int(-1, 1),
        };

        /// <summary>
        /// true 면 칸의 두 축으로만 움직입니다. 화면에서는 항상 대각선(남동·남서·북동·북서)이라
        /// 걷기 애니메이션이 4방향만 있어도 됩니다.
        /// </summary>
        public bool axisMovesOnly = true;

        public void Init(int w, int h, Vector2 origin)
        {
            width = w;
            height = h;
            this.origin = origin;
            _blocked = new bool[w, h];
        }

        public Vector2 CellToWorld(Vector2Int c) => CellToWorld(c.x, c.y);

        public Vector2 CellToWorld(float c, float r) =>
            origin + new Vector2((c - r) * HalfW, -(c + r) * HalfH);

        public Vector2Int WorldToCell(Vector2 p)
        {
            Vector2 d = p - origin;
            float a = d.x / HalfW;   // c - r
            float b = -d.y / HalfH;  // c + r
            return new Vector2Int(Mathf.RoundToInt((a + b) * 0.5f), Mathf.RoundToInt((b - a) * 0.5f));
        }

        public Vector2 Center => CellToWorld((width - 1) * 0.5f, (height - 1) * 0.5f);

        public bool InBounds(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < width && c.y < height;

        public bool IsWalkable(Vector2Int c) => InBounds(c) && !_blocked[c.x, c.y];

        public void Block(Vector2Int c)
        {
            if (InBounds(c)) _blocked[c.x, c.y] = true;
        }

        /// <summary>가구를 다시 놓기 전에 막힌 칸을 모두 풉니다.</summary>
        public void Unblock(Vector2Int c)
        {
            if (InBounds(c)) _blocked[c.x, c.y] = false;
        }

        public void ClearBlocks() => _blocked = new bool[width, height];

        /// <summary>아래쪽(앞쪽)에 있을수록 나중에 그려지도록 하는 정렬값.</summary>
        public static int SortOrder(float groundY) => Mathf.RoundToInt(-groundY * 100f);

        public Vector2Int RandomWalkableCell()
        {
            for (int i = 0; i < 200; i++)
            {
                var c = new Vector2Int(Random.Range(0, width), Random.Range(0, height));
                if (IsWalkable(c)) return c;
            }
            return Vector2Int.zero;
        }

        /// <summary>8방향 너비 우선 탐색. 대각선으로 가구 모서리를 가로지르지는 않습니다.</summary>
        public List<Vector2Int> FindPath(Vector2Int from, Vector2Int to)
        {
            var path = new List<Vector2Int>();
            if (!IsWalkable(to)) return path;
            if (!InBounds(from)) from = NearestWalkable(from);

            var prev = new Dictionary<Vector2Int, Vector2Int>();
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(from);
            prev[from] = from;

            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                if (cur == to) break;
                for (int i = 0; i < (axisMovesOnly ? 4 : Dirs.Length); i++)
                {
                    var d = Dirs[i];
                    var n = cur + d;
                    if (prev.ContainsKey(n) || !IsWalkable(n)) continue;
                    if (d.x != 0 && d.y != 0 &&
                        (!IsWalkable(new Vector2Int(cur.x + d.x, cur.y)) || !IsWalkable(new Vector2Int(cur.x, cur.y + d.y))))
                        continue;
                    prev[n] = cur;
                    queue.Enqueue(n);
                }
            }

            if (!prev.ContainsKey(to)) return path;
            for (var c = to; c != from; c = prev[c]) path.Add(c);
            path.Reverse();
            return path;
        }

        public Vector2Int NearestWalkable(Vector2Int c)
        {
            Vector2Int best = RandomWalkableCell();
            int bestD = int.MaxValue;
            for (int x = 0; x < width; x++)
                for (int y = 0; y < height; y++)
                {
                    var p = new Vector2Int(x, y);
                    if (!IsWalkable(p)) continue;
                    int d = Mathf.Abs(p.x - c.x) + Mathf.Abs(p.y - c.y);
                    if (d < bestD) { bestD = d; best = p; }
                }
            return best;
        }
    }
}
