using System.Collections.Generic;
using UnityEngine;

namespace PhotoIdle
{
    /// <summary>
    /// '배달시키기' 로 시킨 음식이 담긴 흰 봉투. 방 바닥의 빈 칸에 놓이고, 라코코가 가서 열면 음식이 나옵니다.
    /// 저장 파일의 <see cref="Delivery"/> 하나와 짝 (방을 다시 만들어도 같은 자리에 다시 놓임).
    /// </summary>
    public class DeliveryBag : MonoBehaviour
    {
        public static readonly List<DeliveryBag> All = new List<DeliveryBag>();

        public Delivery data;
        public Vector2Int cell;
        public SpriteRenderer sr;
        /// <summary>길이 막혀 못 갔으면 잠깐 뒤에 다시 가 봄.</summary>
        public float retryAt;

        IsoRoom _room;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        /// <summary>라코코가 가지러 갈 봉투 (가장 먼저 시킨 것부터).</summary>
        public static DeliveryBag Pending
        {
            get
            {
                foreach (var b in All)
                    if (b != null && b.isActiveAndEnabled && Time.time >= b.retryAt) return b;
                return null;
            }
        }

        public ShopItem Food => data != null ? ShopCatalog.Get(data.id) : null;

        public static Sprite BagSprite(bool open) => Art.Load(open ? "bag_open" : "bag", new Vector2(8f, 3f));

        /// <summary>음식 그림 (손에 들 크기: 주인공과 같은 PPU 64).</summary>
        public static Sprite FoodSprite(string id) => Art.Load("Food/" + id, new Vector2(8f, 2f), 64);

        /// <summary>봉투를 만들어 놓습니다. 자리가 없거나 그 칸이 막혔으면 빈 칸을 새로 골라 저장합니다.</summary>
        public static DeliveryBag Spawn(Transform parent, IsoRoom room, Delivery d, Vector2Int? avoid)
        {
            var cell = new Vector2Int(d.c, d.r);
            if (!room.IsWalkable(cell) || cell == avoid || !KeepsRoomConnected(room, cell, avoid))
            {
                if (!PickCell(room, avoid, out cell)) return null;
                d.c = cell.x;
                d.r = cell.y;
                GameManager.I?.Save();
            }
            var go = new GameObject("DeliveryBag_" + d.id);
            go.transform.SetParent(parent, false);
            go.transform.position = room.CellToWorld(cell);
            var b = go.AddComponent<DeliveryBag>();
            b.data = d;
            b.cell = cell;
            b._room = room;
            b.sr = go.AddComponent<SpriteRenderer>();
            b.sr.sprite = BagSprite(false);
            b.sr.sortingOrder = IsoRoom.SortOrder(go.transform.position.y);
            room.Block(cell);
            return b;
        }

        /// <summary>바닥의 빈 칸 하나 (가구를 쓰러 서는 칸·주인공이 선 칸은 빼고, 막아도 방이 둘로 갈리지 않는 칸).</summary>
        static bool PickCell(IsoRoom room, Vector2Int? avoid, out Vector2Int cell)
        {
            var cands = new List<Vector2Int>();
            for (int x = 0; x < room.width; x++)
                for (int y = 0; y < room.height; y++)
                {
                    var c = new Vector2Int(x, y);
                    if (!room.IsWalkable(c) || c == avoid) continue;
                    bool standing = false;
                    foreach (var f in Furniture.All) if (f != null && f.standCell == c) { standing = true; break; }
                    if (standing) continue;
                    cands.Add(c);
                }
            // 섞어서 앞에서부터: 방을 가르지 않는 칸
            for (int i = cands.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (cands[i], cands[j]) = (cands[j], cands[i]); }
            foreach (var c in cands)
                if (KeepsRoomConnected(room, c, avoid)) { cell = c; return true; }
            cell = default;
            return false;
        }

        /// <summary>그 칸을 막아도 나머지 빈 칸이 모두 이어져 있는지.</summary>
        static bool KeepsRoomConnected(IsoRoom room, Vector2Int block, Vector2Int? from)
        {
            int total = 0;
            Vector2Int start = new Vector2Int(-1, -1);
            for (int x = 0; x < room.width; x++)
                for (int y = 0; y < room.height; y++)
                {
                    var c = new Vector2Int(x, y);
                    if (c == block || !room.IsWalkable(c)) continue;
                    total++;
                    if (start.x < 0 || (from.HasValue && c == from.Value)) start = c;
                }
            if (total == 0) return false;
            var seen = new HashSet<Vector2Int> { start };
            var q = new Queue<Vector2Int>();
            q.Enqueue(start);
            var dirs = new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            while (q.Count > 0)
            {
                var cur = q.Dequeue();
                foreach (var d in dirs)
                {
                    var n = cur + d;
                    if (n == block || seen.Contains(n) || !room.IsWalkable(n)) continue;
                    seen.Add(n);
                    q.Enqueue(n);
                }
            }
            return seen.Count == total;
        }

        public void Open()
        {
            var s = BagSprite(true);
            if (s != null) sr.sprite = s;
        }

        /// <summary>다 먹은 봉투를 치웁니다 (그 칸도 다시 걸을 수 있게).</summary>
        public void Remove()
        {
            if (_room != null) _room.Unblock(cell);
            All.Remove(this);
            Destroy(gameObject);
        }
    }
}
