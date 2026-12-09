using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;

namespace PhotoIdle
{
    /// <summary>
    /// 아이소메트릭 방(바닥, 벽, 앞쪽 낮은 벽)과 상점에서 산 가구, 조명, 주인공을 만듭니다.
    /// 처음에는 회색 빈 방에 신문지 한 장뿐이고, 상점에서 가구·벽지·바닥을 사면 방을 다시 만듭니다 (Rebuild).
    /// 바닥·벽은 ArtSource/make_room_tiles.ps1, 가구는 ArtSource/make_furniture.ps1 로 직접 그린 도트입니다.
    /// </summary>
    public static class WorldBuilder
    {
        const int BackWallLevels = 3;   // 뒷벽 높이 (블록 1개 = 16px)
        const int FloorOrder = -32000;

        /// <summary>
        /// 가구 한 개 (ArtSource/make_furniture.ps1 로 그린 그림): 상점 id, 놓을 칸 (c0, r0) 과 바닥 크기 (u = c 방향, v = r 방향, 픽셀, 한 칸 = 16).
        /// 그림은 바닥이 정확히 칸 (c0, r0) 의 뒤쪽 꼭짓점에서 시작하도록 그려져 있어서 벽을 뚫지 않습니다.
        /// </summary>
        /// <summary>가구 앞면이 보는 쪽 (칸 방향). SW = r+, SE = c+, NE = r-, NW = c-.</summary>
        public enum Side { SW, SE, NE, NW }

        static Side Mirror(Side s) => s == Side.SW ? Side.SE : s == Side.SE ? Side.SW : s == Side.NE ? Side.NW : Side.NE;
        static Side Opposite(Side s) => s == Side.SW ? Side.NE : s == Side.NE ? Side.SW : s == Side.SE ? Side.NW : Side.SE;
        /// <summary>그쪽 옆 칸에 서서 가구를 바라볼 때의 주인공 방향.</summary>
        static string FacingFrom(Side s) => s == Side.SW ? "north-east" : s == Side.SE ? "north-west" : s == Side.NE ? "south-west" : "south-east";

        struct Prop
        {
            public string item, art;
            public int c0, r0, u, v;
            public Side front;      // 그림에서 앞면 (뒤집으면 좌우가 바뀜)
            public bool sideFirst;  // 침대처럼 옆에서 쓰는 가구

            public Prop(string item, string art, int c0, int r0, int u, int v, Side front, bool sideFirst = false)
            {
                this.item = item; this.art = art;
                this.c0 = c0; this.r0 = r0; this.u = u; this.v = v;
                this.front = front; this.sideFirst = sideFirst;
            }

            /// <summary>180도 돌린 뒷모습 그림 (ArtSource/make_furniture.ps1).</summary>
            public string BackArt => art + "_back";
            public int Cols => Mathf.CeilToInt(u / 16f);
            public int Rows => Mathf.CeilToInt(v / 16f);
            /// <summary>그림에서 바닥 앞쪽 꼭짓점 픽셀 (왼쪽 아래 기준, 그림 여백 8px).</summary>
            public Vector2 PivotPx => new Vector2(8 + u, 8);
        }

        /// <summary>
        /// 놓인 자리. 방향(rot)은 0..3: 회전 버튼을 누를 때마다 90도씩 (앞면 SW → SE → NE → NW, 그림의 앞면 기준).
        /// 1비트 = 뒤집음(flip): 그림을 좌우로 뒤집어서 바닥 크기의 c·r 방향이 바뀝니다.
        ///   그림의 피벗이 바닥 앞쪽 꼭짓점이라, 그 점을 기준으로 뒤집으면 바닥 마름모가 정확히 맞습니다.
        /// 2비트 = 뒷모습(back): 180도 돌린 그림 ({그림}_back.png). 바닥 크기는 그대로.
        /// </summary>
        public struct Placement
        {
            public int c0, r0;
            public int rot;
            public bool flip, back;
            public int cols, rows;  // 칸 수 (뒤집힘 반영)
            public float uc, vr;    // c·r 방향 바닥 크기 (칸, 뒤집힘 반영)
            public Side front;      // 실제 앞면

            public Vector2 FrontCorner => new Vector2(c0 - 0.5f + uc, r0 - 0.5f + vr);
            public Vector2 Center => new Vector2(c0 - 0.5f + uc / 2f, r0 - 0.5f + vr / 2f);
            public bool Covers(Vector2Int cell) => cell.x >= c0 && cell.x < c0 + cols && cell.y >= r0 && cell.y < r0 + rows;
        }

        public static bool RotFlip(int rot) => (rot & 1) != 0;
        public static bool RotBack(int rot) => (rot & 2) != 0;
        public static int MakeRot(bool flip, bool back) => (flip ? 1 : 0) | (back ? 2 : 0);

        static Placement MakePlacement(Prop p, int c0, int r0, int rot)
        {
            rot &= 3;
            bool flip = RotFlip(rot), back = RotBack(rot);
            var front = flip ? Mirror(p.front) : p.front;
            return new Placement
            {
                c0 = c0, r0 = r0, rot = rot, flip = flip, back = back,
                cols = flip ? p.Rows : p.Cols,
                rows = flip ? p.Cols : p.Rows,
                uc = (flip ? p.v : p.u) / 16f,
                vr = (flip ? p.u : p.v) / 16f,
                front = back ? Opposite(front) : front,
            };
        }

        // 칸 방향: c+ = 화면 오른쪽 아래, r+ = 화면 왼쪽 아래.
        // 오른쪽 뒷벽은 r = -1 줄, 왼쪽 뒷벽은 c = -1 줄입니다.
        static readonly Prop[] Props =
        {
            new Prop("bed",          "bed",          6, 0, 32, 48, Side.SW, sideFirst: true), // 머리판을 오른쪽 뒷벽에 붙임 (2 x 3칸)
            new Prop("lamp",         "nightstand",   8, 0, 16, 16, Side.SW),  // 침대 머리맡 버섯 스탠드
            new Prop("desk",         "desk",         1, 0, 32, 16, Side.SW),  // 컴퓨터 책상 (오른쪽 뒷벽, 2 x 1칸)
            new Prop("chair",        "chair",        1, 1, 16, 16, Side.NE),  // 책상을 바라보는 의자
            new Prop("bookshelf",    "bookshelf",    0, 3, 11, 32, Side.SE),  // 왼쪽 뒷벽 책장 (얇게, 2칸)
            new Prop("plant",        "plant",        4, 0, 16, 16, Side.SW),  // 창문 아래 화분
            new Prop("plant_flower", "plant_flower", 3, 0, 16, 16, Side.SW),  // 창문 아래 꽃 화분
        };

        static bool TryGetProp(string item, out Prop prop)
        {
            foreach (var p in Props) if (p.item == item) { prop = p; return true; }
            prop = default;
            return false;
        }

        /// <summary>지금 방에 놓인 가구 자리 (Rebuild 마다 새로 채움).</summary>
        static readonly Dictionary<string, Placement> _placed = new Dictionary<string, Placement>();

        public static IsoRoom Room => _room;
        public static bool IsMovable(string item) => TryGetProp(item, out _) && _placed.ContainsKey(item);
        public static bool TryGetPlacement(string item, out Placement pl) => _placed.TryGetValue(item, out pl);

        /// <summary>그 가구를 (c0, r0, rot) 에 놓았을 때 차지하는 칸 (옮기는 동안 바닥 격자에 표시).</summary>
        public static bool TryMakePlacement(string item, int c0, int r0, int rot, out Placement pl)
        {
            pl = default;
            if (!TryGetProp(item, out var prop)) return false;
            pl = MakePlacement(prop, c0, r0, rot);
            return true;
        }

        /// <summary>그 방향의 가구 그림 (뒷모습 그림이 없으면 앞모습).</summary>
        public static Sprite PropSprite(string item, int rot)
        {
            if (!TryGetProp(item, out var p)) return null;
            return (RotBack(rot) ? Art.Load(p.BackArt, p.PivotPx) : null) ?? Art.Load(p.art, p.PivotPx);
        }

        /// <summary>
        /// 의자를 끄는 동안 강조할 책상 앞 빈 칸들과, 거기 놓을 때 의자가 책상을 보게 하는 방향.
        /// 책상이 없으면 false.
        /// </summary>
        public static bool TryGetDeskSeatCells(List<Vector2Int> cells, out int chairRot)
        {
            cells.Clear();
            chairRot = 0;
            if (!_placed.TryGetValue("desk", out var dpl) || !TryGetProp("chair", out var chair)) return false;
            // 책상 앞면의 반대쪽을 보게 합니다
            var want = Opposite(dpl.front);
            for (int rot = 0; rot < 4; rot++)
                if (MakePlacement(chair, 0, 0, rot).front == want) chairRot = rot;
            foreach (var cell in FrontCells(dpl))
                if (CanPlace("chair", cell.x, cell.y, chairRot)) cells.Add(cell);
            return true;
        }

        static List<Vector2Int> FrontCells(Placement pl)
        {
            var list = new List<Vector2Int>();
            switch (pl.front)
            {
                case Side.SW: for (int c = pl.c0; c < pl.c0 + pl.cols; c++) list.Add(new Vector2Int(c, pl.r0 + pl.rows)); break;
                case Side.NE: for (int c = pl.c0; c < pl.c0 + pl.cols; c++) list.Add(new Vector2Int(c, pl.r0 - 1)); break;
                case Side.SE: for (int r = pl.r0; r < pl.r0 + pl.rows; r++) list.Add(new Vector2Int(pl.c0 + pl.cols, r)); break;
                default: for (int r = pl.r0; r < pl.r0 + pl.rows; r++) list.Add(new Vector2Int(pl.c0 - 1, r)); break;
            }
            return list;
        }

        /// <summary>그 가구를 (c0, r0, rot) 에 놓을 수 있는지: 방 안이고 다른 가구와 겹치지 않음.</summary>
        public static bool CanPlace(string item, int c0, int r0, int rot)
        {
            if (!TryGetProp(item, out var prop) || _room == null) return false;
            var pl = MakePlacement(prop, c0, r0, rot);
            if (pl.c0 < 0 || pl.r0 < 0 || pl.c0 + pl.cols > _room.width || pl.r0 + pl.rows > _room.height) return false;
            foreach (var kv in _placed)
            {
                if (kv.Key == item) continue;
                var o = kv.Value;
                bool overlap = pl.c0 < o.c0 + o.cols && o.c0 < pl.c0 + pl.cols && pl.r0 < o.r0 + o.rows && o.r0 < pl.r0 + pl.rows;
                if (overlap) return false;
            }
            return true;
        }

        /// <summary>옮기는 동안 미리 보기: 그 자리에 놓았을 때 그림 위치(앞쪽 꼭짓점)와 정렬 순서.</summary>
        public static Vector2 PreviewPosition(string item, int c0, int r0, int rot, out int sortOrder)
        {
            sortOrder = 0;
            if (!TryGetProp(item, out var prop) || _room == null) return Vector2.zero;
            var pl = MakePlacement(prop, c0, r0, rot);
            sortOrder = IsoRoom.SortOrder(_room.CellToWorld(pl.Center.x, pl.Center.y).y);
            return _room.CellToWorld(pl.FrontCorner.x, pl.FrontCorner.y);
        }

        /// <summary>그 자리 둘레에서 가구를 쓰러 설 수 있는 칸들 (앞면 먼저) 과 그때 바라볼 방향.</summary>
        static List<(Vector2Int cell, string face)> StandCandidates(Placement pl, bool sideFirst)
        {
            var front = new List<(Vector2Int, string)>();
            var sides = new List<(Vector2Int, string)>();
            var back = new List<(Vector2Int, string)>();
            void AddSide(Side s, List<(Vector2Int, string)> list)
            {
                string face = FacingFrom(s);
                switch (s)
                {
                    case Side.SW: for (int c = pl.c0; c < pl.c0 + pl.cols; c++) list.Add((new Vector2Int(c, pl.r0 + pl.rows), face)); break;
                    case Side.NE: for (int c = pl.c0; c < pl.c0 + pl.cols; c++) list.Add((new Vector2Int(c, pl.r0 - 1), face)); break;
                    case Side.SE: for (int r = pl.r0; r < pl.r0 + pl.rows; r++) list.Add((new Vector2Int(pl.c0 + pl.cols, r), face)); break;
                    case Side.NW: for (int r = pl.r0; r < pl.r0 + pl.rows; r++) list.Add((new Vector2Int(pl.c0 - 1, r), face)); break;
                }
            }
            AddSide(pl.front, front);
            bool frontIsR = pl.front == Side.SW || pl.front == Side.NE;
            // 옆면: 앞면이 r 쪽이면 c 쪽 두 면. 가운데 칸부터 (침대 옆구리)
            AddSide(frontIsR ? Side.NW : Side.NE, sides);
            AddSide(frontIsR ? Side.SE : Side.SW, sides);
            sides.Sort((a, b) => MidDistance(a.Item1, pl).CompareTo(MidDistance(b.Item1, pl)));
            AddSide(Opposite(pl.front), back);

            var all = new List<(Vector2Int, string)>();
            if (sideFirst) { all.AddRange(sides); all.AddRange(front); }
            else { all.AddRange(front); all.AddRange(sides); }
            all.AddRange(back);
            return all;
        }

        static float MidDistance(Vector2Int cell, Placement pl)
        {
            float mc = pl.c0 + (pl.cols - 1) / 2f, mr = pl.r0 + (pl.rows - 1) / 2f;
            return Mathf.Abs(cell.x - mc) + Mathf.Abs(cell.y - mr);
        }

        /// <summary>그림 기준 칸 좌표 (a: 그림의 c 방향, b: 그림의 r 방향, 가구 뒤쪽 칸 기준) → 가구 transform 의 로컬 위치 (뒤집히면 transform 이 같이 뒤집음).</summary>
        static Vector2 ArtLocal(Prop p, Placement pl, float a, float b)
        {
            if (pl.back) { a = p.u / 16f - 1f - a; b = p.v / 16f - 1f - b; } // 뒷모습: 바닥 가운데 기준 180도
            float da = a - (-0.5f + p.u / 16f), db = b - (-0.5f + p.v / 16f);
            return new Vector2((da - db) * 0.5f, -(da + db) * 0.25f);
        }

        /// <summary>상점 카드에 보여줄 가구 그림 (방에 놓을 때와 같은 피벗).</summary>
        public static Sprite PreviewSprite(string item)
        {
            if (item == "rug") return Art.IsoRug(4, 3, Art.RugStyle.Modern);
            foreach (var p in Props) if (p.item == item) return Art.Load(p.art, p.PivotPx);
            return null;
        }

        // ───────── 창문: 뒷벽 어디든 (블록 2개 너비, 둘째·셋째 단) ─────────

        /// <summary>창문 자리: 왼쪽 뒷벽(c = -1)이면 r = index..index+1, 오른쪽 뒷벽(r = -1)이면 c = index..index+1.</summary>
        public struct WallSlot
        {
            public bool left;
            public int index;
            public WallSlot(bool left, int index) { this.left = left; this.index = index; }
            public static bool operator ==(WallSlot a, WallSlot b) => a.left == b.left && a.index == b.index;
            public static bool operator !=(WallSlot a, WallSlot b) => !(a == b);
            public override bool Equals(object o) => o is WallSlot s && s == this;
            public override int GetHashCode() => (left ? 1000 : 0) + index;
        }

        public const string WindowItem = "window";
        static readonly WallSlot DefaultWindow = new WallSlot(false, 3); // 오른쪽 뒷벽 c = 3..4
        static WallSlot? _windowPreview;   // 창문을 끄는 동안 미리 보는 자리

        static int WallLength(bool left) => left ? _room.height : _room.width;

        /// <summary>벽 안에 들어오게 고친 자리.</summary>
        public static WallSlot ClampSlot(bool left, int index) => new WallSlot(left, Mathf.Clamp(index, 0, Mathf.Max(0, WallLength(left) - 2)));

        /// <summary>저장된 창문 자리 (없으면 기본 자리).</summary>
        public static WallSlot Window
        {
            get
            {
                var p = GM?.GetPlacement(WindowItem);
                if (p == null) return ClampSlot(DefaultWindow.left, DefaultWindow.index);
                return ClampSlot(p.flip, p.flip ? p.r : p.c);
            }
        }

        /// <summary>그 자리 창문의 가운데 (월드).</summary>
        public static Vector2 WindowCenter(WallSlot s)
        {
            Vector2 a = s.left ? _room.CellToWorld(-1, s.index) : _room.CellToWorld(s.index, -1);
            Vector2 b = s.left ? _room.CellToWorld(-1, s.index + 1) : _room.CellToWorld(s.index + 1, -1);
            return (a + b) * 0.5f + new Vector2(0f, 1.0f);
        }

        /// <summary>월드 점에서 가장 가까운 창문 자리 (두 뒷벽 모두에서).</summary>
        public static WallSlot NearestWindowSlot(Vector2 world)
        {
            var best = Window;
            float bestD = float.MaxValue;
            for (int side = 0; side < 2; side++)
            {
                bool left = side == 1;
                for (int i = 0; i <= WallLength(left) - 2; i++)
                {
                    var s = new WallSlot(left, i);
                    float d = (WindowCenter(s) - world).sqrMagnitude;
                    if (d < bestD) { bestD = d; best = s; }
                }
            }
            return best;
        }

        /// <summary>창문을 끄는 동안: 그 자리에 창문이 있는 벽으로 벽만 다시 만듭니다 (null = 저장된 자리).</summary>
        public static void PreviewWindow(WallSlot? slot)
        {
            if (_room == null || _contents == null) return;
            _windowPreview = slot;
            if (_walls != null)
            {
                _walls.gameObject.SetActive(false);
                Object.Destroy(_walls.gameObject);
            }
            _walls = BuildWalls(_contents, _room, GM != null ? GM.Wallpaper : ShopCatalog.Get(ShopCatalog.DefaultWallpaper));
        }

        /// <summary>저장할 때 쓰는 자리 (FurniturePlacement 의 c, r, flip).</summary>
        public static void WindowToPlacement(WallSlot s, out int c, out int r, out bool flip)
        {
            c = s.left ? -1 : s.index;
            r = s.left ? s.index : -1;
            flip = s.left;
        }

        // 침대 그림(bed.png)에서 잘 때 턱이 놓일 픽셀 (왼쪽 위 기준).
        // 누운 머리는 턱 아래(목)가 잘려 있으니, 이불 윗단 (56, 38) 보다 발 쪽 이불 안에 턱을 두어 이불이 목을 덮게 합니다.
        // 감은 눈은 이불 위로 보이게 (베개 쪽 (58, 33) 에서 침대 발 쪽으로 6픽셀)
        static readonly Vector2 BedPillowPx = new Vector2(52.5f, 35.7f);
        // 뒷모습 침대 (bed_back.png): 베개가 카메라 쪽. 앞모습을 180도 돌린 자리: 이불 윗단 가운데 (42, 42) 에서
        // 앞모습 턱 (BedPillowPx - 윗단 (56, 38)) 의 반대만큼 (+3.5, +2.3). 거꾸로 누운 얼굴, 정수리는 낮은 머리판 쪽. 이불 볼록함도 같은 자리에서 시작
        static readonly Vector2 BedBackChinPx = new Vector2(45.5f, 44.3f);
        // 뒷모습 침대에서 잘 때 머리 앞에 덧그리는 머리판의 불투명도 (침대 그림의 머리판 위에 얹혀서, 머리가 없는 곳은 색이 그대로)
        const float HeadboardSeeThrough = 0.45f;

        // 침대가 없을 때 졸러 가는 신문지 자리 (작은 방에서는 안쪽으로)
        static Vector2Int NewspaperCell => new Vector2Int(Mathf.Min(5, _room.width - 2), Mathf.Min(4, _room.height - 2));

        /// <summary>상점에서 고른 방 크기 (칸).</summary>
        static Vector2Int RoomCells()
        {
            var size = GM?.RoomSize;
            return size != null ? new Vector2Int(size.w, size.h) : new Vector2Int(10, 8);
        }

        /// <summary>방 가운데가 화면 가운데보다 살짝 아래 (벽이 위로 솟아 있으니).</summary>
        static void CenterRoom() => _room.origin = -(_room.CellToWorld((_room.width - 1) * 0.5f, (_room.height - 1) * 0.5f) - _room.origin) + new Vector2(0f, -0.75f);

        static Transform _root, _contents, _walls;
        static IsoRoom _room;
        static CharacterWander _hero;

        static GameManager GM => GameManager.I;
        static bool Has(string item) => GM != null && GM.Owns(item);

        public static CharacterWander Build()
        {
            _root = new GameObject("World").transform;

            _room = _root.gameObject.AddComponent<IsoRoom>();
            var cells = RoomCells();
            _room.Init(cells.x, cells.y, Vector2.zero);
            CenterRoom();
            _root.gameObject.AddComponent<FurnitureMover>();

            SetupCamera();
            SetupGlobalLight();
            BuildContents();

            _hero = SpawnHero(_root, _room);
            _hero.SetRestSpots(_bed, Has("bed") ? (Vector2Int?)null : NewspaperCell);

            if (GM != null)
            {
                GM.RoomChanged -= Rebuild;
                GM.RoomChanged += Rebuild;
                GM.DeliveryAdded -= OnDeliveryAdded;
                GM.DeliveryAdded += OnDeliveryAdded;
            }
            return _hero;
        }

        /// <summary>상점에서 산 것이 바뀌면 방 안을 통째로 다시 만듭니다. 주인공은 자고 있었다면 깨워서 비어 있는 칸으로 옮깁니다.</summary>
        public static void Rebuild()
        {
            if (_room == null) return;
            _hero?.PrepareForRebuild();
            _windowPreview = null;
            _contents.gameObject.SetActive(false); // 바로 가구 목록에서 빠지게 (Destroy 는 프레임 끝에)
            Object.Destroy(_contents.gameObject);

            var cells = RoomCells();
            if (cells.x != _room.width || cells.y != _room.height)
            {
                // 방 크기가 바뀜: 칸 좌표를 새로 잡고, 주인공은 같은 칸(방 안으로 당겨서)에 둡니다
                Vector2Int heroCell = _hero != null ? _room.WorldToCell(_hero.transform.position) : Vector2Int.zero;
                _room.Init(cells.x, cells.y, Vector2.zero);
                CenterRoom();
                if (_hero != null)
                {
                    heroCell = new Vector2Int(Mathf.Clamp(heroCell.x, 0, cells.x - 1), Mathf.Clamp(heroCell.y, 0, cells.y - 1));
                    _hero.transform.position = _room.CellToWorld(heroCell);
                }
            }
            else _room.ClearBlocks();
            BuildContents();
            _hero?.SetRestSpots(_bed, Has("bed") ? (Vector2Int?)null : NewspaperCell);
            _hero?.ResumeAfterRebuild();
        }

        static Bed _bed;

        static void BuildContents()
        {
            _contents = new GameObject("Room").transform;
            _contents.SetParent(_root);
            var wall = GM != null ? GM.Wallpaper : ShopCatalog.Get(ShopCatalog.DefaultWallpaper);
            var floor = GM != null ? GM.Floor : ShopCatalog.Get(ShopCatalog.DefaultFloor);
            BuildFloor(_contents, _room, floor);
            _walls = BuildWalls(_contents, _room, wall);
            _bed = BuildProps(_contents, _room);
            BuildDeliveries();
        }

        /// <summary>시켜 놓고 아직 안 먹은 배달 봉투들을 바닥에 놓습니다.</summary>
        static void BuildDeliveries()
        {
            if (GM == null || GM.Data.deliveries == null) return;
            Vector2Int? heroCell = _hero != null ? _room.WorldToCell(_hero.transform.position) : (Vector2Int?)null;
            foreach (var d in GM.Data.deliveries.ToArray()) DeliveryBag.Spawn(_contents, _room, d, heroCell);
        }

        /// <summary>'배달시키기' 로 막 시킨 음식: 빈 바닥에 흰 봉투가 놓입니다.</summary>
        static void OnDeliveryAdded(Delivery d)
        {
            if (_room == null || _contents == null) return;
            Vector2Int? heroCell = _hero != null ? _room.WorldToCell(_hero.transform.position) : (Vector2Int?)null;
            var bag = DeliveryBag.Spawn(_contents, _room, d, heroCell);
            if (bag != null) AudioManager.Play(Sfx.Open, 0.5f);
        }

        static void SetupCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
                cam.tag = "MainCamera";
            }
            cam.orthographic = true;
            cam.orthographicSize = 270f / 2f / Art.PPU;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.backgroundColor = new Color32(0xAD, 0xC9, 0xDC, 255); // CatRoomFree 의 옅은 하늘색 배경
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.allowMSAA = false;
            cam.allowHDR = false;

            // 480×270 기준 해상도를 정수 배율로 키워서 도트가 번지지 않게 합니다 (1080p = 4배)
            var ppc = cam.GetComponent<PixelPerfectCamera>();
            if (ppc == null) ppc = cam.gameObject.AddComponent<PixelPerfectCamera>();
            ppc.assetsPPU = Art.PPU;
            ppc.refResolutionX = 480;
            ppc.refResolutionY = 270;
            ppc.gridSnapping = PixelPerfectCamera.GridSnapping.PixelSnapping;
            ppc.cropFrame = PixelPerfectCamera.CropFrame.None;

            // 캐릭터 클릭을 위해 2D 레이캐스터 추가
            if (cam.GetComponent<Physics2DRaycaster>() == null) cam.gameObject.AddComponent<Physics2DRaycaster>();
        }

        static void BuildFloor(Transform root, IsoRoom room, ShopItem style)
        {
            // floor_modern.png: 윗면 마름모의 가운데가 왼쪽 아래 기준 (16, 13) 픽셀. 크림 마루 색을 바닥 색으로 바꿔 씁니다
            var sprite = FloorSprite(style);
            if (sprite == null) return;

            var floor = new GameObject("Floor").transform;
            floor.SetParent(root);
            for (int c = 0; c < room.width; c++)
                for (int r = 0; r < room.height; r++)
                {
                    var sr = NewSprite(floor, $"Floor_{c}_{r}", sprite, room.CellToWorld(c, r));
                    // 뒤쪽 타일부터 그려야 타일 옆면이 앞 타일에 가려집니다
                    sr.sortingOrder = FloorOrder + c + r;
                }
        }

        /// <summary>바닥 색이 적용된 바닥 타일 한 장 (상점 미리보기에도 씀).</summary>
        public static Sprite FloorSprite(ShopItem style) =>
            Art.LoadRecolored("floor_modern", new Vector2(16, 13), style.id, Art.FloorMap(style.colorA));

        /// <summary>벽지 색이 적용된 벽 블록 한 개 (상점 미리보기에도 씀).</summary>
        public static Sprite WallSprite(ShopItem style, string name = "wall_modern") =>
            Art.LoadRecolored(name, new Vector2(16, 9), style.id, Art.WallMap(style.colorA, style.colorB));

        static Transform BuildWalls(Transform root, IsoRoom room, ShopItem style)
        {
            // wall_modern.png (32x34): 아랫면 마름모의 가운데가 (16, 9) 픽셀, 블록 하나 높이 16px
            // wall_modern_base.png: 같은 모양에 흰 걸레받이 (맨 아랫단)
            var sprite = WallSprite(style);
            var baseSprite = WallSprite(style, "wall_modern_base") ?? sprite;
            if (sprite == null) return null;

            var walls = new GameObject("Walls").transform;
            walls.SetParent(root);
            int W = room.width, H = room.height;

            // 창문 벽 (L: 왼쪽 면에 창문 = 오른쪽 뒷벽, R: 오른쪽 면에 창문 = 왼쪽 뒷벽).
            // 창문 하나는 블록 2개 너비 (a, b) × 2단 (lo = 둘째 단, hi = 셋째 단)
            Sprite[] Win(string side, string part) => new[]
            {
                WallSprite(style, $"wall_window_{side}_lo_{part}"),
                WallSprite(style, $"wall_window_{side}_hi_{part}"),
            };
            bool hasWindow = Has(WindowItem);
            var slot = _windowPreview ?? Window;
            var winParts = new List<SpriteRenderer>();
            Sprite[] winA = null, winB = null;
            if (hasWindow)
            {
                string side = slot.left ? "R" : "L";
                winA = Win(side, "a");
                winB = Win(side, "b");
            }

            // 뒷벽: 오른쪽 위 (r = -1), 왼쪽 위 (c = -1)
            for (int c = -1; c <= W; c++)
            {
                Sprite[] win = !hasWindow || slot.left ? null : c == slot.index ? winA : c == slot.index + 1 ? winB : null;
                WallColumn(walls, room, sprite, baseSprite, c, -1, BackWallLevels, win, winParts);
            }
            for (int r = 0; r <= H; r++)
            {
                Sprite[] win = !hasWindow || !slot.left ? null : r == slot.index ? winA : r == slot.index + 1 ? winB : null;
                WallColumn(walls, room, sprite, baseSprite, -1, r, BackWallLevels, win, winParts);
            }

            // 창문도 가구처럼 길게 눌러 다른 벽 자리로 옮길 수 있게
            if (winParts.Count > 0)
            {
                var go = new GameObject("Window");
                go.transform.SetParent(walls);
                var f = go.AddComponent<Furniture>();
                f.item = WindowItem;
                f.use = FurnitureUse.None;
                f.parts = winParts.ToArray();
                f.sr = winParts[0];
                f.movable = true;
            }

            // 앞쪽 낮은 벽: 오른쪽 아래 (c = W), 왼쪽 아래 (r = H)
            for (int r = 0; r <= H; r++) WallColumn(walls, room, sprite, baseSprite, W, r, 1, null);
            for (int c = 0; c < W; c++) WallColumn(walls, room, sprite, baseSprite, c, H, 1, null);
            return walls;
        }

        static void WallColumn(Transform parent, IsoRoom room, Sprite sprite, Sprite baseSprite, int c, int r, int levels, Sprite[] window, List<SpriteRenderer> windowParts = null)
        {
            Vector2 ground = room.CellToWorld(c, r);
            int baseOrder = IsoRoom.SortOrder(ground.y);
            for (int k = 0; k < levels; k++)
            {
                var s = k == 0 ? baseSprite : sprite;
                if (window != null && k >= 1 && k <= 2 && window[k - 1] != null) s = window[k - 1];
                var sr = NewSprite(parent, $"Wall_{c}_{r}_{k}", s, ground + new Vector2(0f, k * 0.5f));
                sr.sortingOrder = baseOrder + k;
                if (window != null && k >= 1 && k <= 2) windowParts?.Add(sr);
            }
        }

        static Bed BuildProps(Transform root, IsoRoom room)
        {
            var props = new GameObject("Props").transform;
            props.SetParent(root);
            Bed bed = null;

            // 가운데 러그 (밟고 지나갈 수 있음)
            if (Has("rug"))
            {
                var rug = NewSprite(props, "Rug", Art.IsoRug(4, 3, Art.RugStyle.Modern), room.CellToWorld(Mathf.Min(3, room.width - 4), Mathf.Min(3, room.height - 3)));
                rug.sortingOrder = FloorOrder + 500;
            }

            // 침대가 생기기 전까지 바닥에 깔린 신문지 (여기서 졸아요)
            if (!Has("bed"))
            {
                var paper = NewSprite(props, "Newspaper", Art.Newspaper(1.7f, 1.2f), room.CellToWorld(NewspaperCell.x - 0.85f, NewspaperCell.y - 0.6f));
                paper.sortingOrder = FloorOrder + 501;
                var nf = paper.gameObject.AddComponent<Furniture>();
                nf.item = "newspaper";
                nf.use = FurnitureUse.Nap;
                nf.sr = paper;
                nf.standCell = NewspaperCell; // 신문지 칸 (가구를 옮겨 막히면 제자리에서 졺)
                nf.faceDir = HeroSpriteSet.FrontDir;
            }

            var placed = new Dictionary<string, Furniture>();
            ResolvePlacements();

            // 1) 놓인 가구 칸을 모두 막고 (서는 칸을 고르려면 먼저 막아야 함)
            foreach (var kv in _placed)
            {
                var pl = kv.Value;
                for (int c = pl.c0; c < pl.c0 + pl.cols; c++)
                    for (int r = pl.r0; r < pl.r0 + pl.rows; r++)
                        room.Block(new Vector2Int(c, r));
            }

            // 2) 그림과 쓰는 법
            foreach (var p in Props)
            {
                if (!_placed.TryGetValue(p.item, out var pl)) continue;
                var pivotPx = p.PivotPx;
                var sprite = PropSprite(p.item, pl.rot);
                if (sprite == null) continue;

                var sr = NewSprite(props, p.art, sprite, room.CellToWorld(pl.FrontCorner.x, pl.FrontCorner.y));
                if (pl.flip) sr.transform.localScale = new Vector3(-1f, 1f, 1f); // 90도 돌림 = 앞쪽 꼭짓점 기준 좌우 뒤집기
                // 정렬은 차지한 바닥의 가운데 기준 (앞쪽 꼭짓점 기준이면 옆에 선 주인공보다 늘 앞에 그려짐)
                sr.sortingOrder = IsoRoom.SortOrder(room.CellToWorld(pl.Center.x, pl.Center.y).y);

                FurnitureUse use = p.item == "bed" ? FurnitureUse.Sleep
                                 : p.item == "desk" ? FurnitureUse.Computer
                                 : p.item == "chair" ? FurnitureUse.Sit
                                 : p.item == "lamp" ? FurnitureUse.Lamp
                                 : p.item == "bookshelf" ? FurnitureUse.Read
                                 : FurnitureUse.Water;
                var f = AddFurniture(sr, p.item, use, pl, p.sideFirst, room);
                f.movable = true;

                if (p.item == "bed" && bed == null)
                {
                    bed = MakeBed(sr, pivotPx, f.standCell, pl.flip, pl.back);
                    f.bed = bed;
                }
                placed[p.item] = f;
            }

            // 스탠드 불빛 (스탠드 칸 위)
            if (placed.TryGetValue("lamp", out var lamp) && TryGetProp("lamp", out var lampProp))
                lamp.glow = PointLight(lamp.transform, ArtLocal(lampProp, _placed["lamp"], 0f, 0f) + new Vector2(0f, 0.8f), new Color(1f, 0.85f, 0.8f), 1.8f, 0.2f);

            // 의자: 앉는 자리 (의자 칸). 앉으면 의자 그림(방석) → 주인공 → 등받이만 따로 그린 그림 순서로 겹쳐서, 방석 위에 앉아 등받이에 기댄 모습
            if (placed.TryGetValue("chair", out var chair))
            {
                var cpl = _placed["chair"];
                chair.hasSeat = true;
                chair.seatPos = room.CellToWorld(cpl.c0, cpl.r0) + new Vector2(0f, ChairSeatLift);
                chair.seatOrder = chair.sr.sortingOrder + 1;
                chair.faceDir = SitFacing(cpl.front);
                // 뒷모습 의자(앉는 사람이 카메라 쪽을 봄)는 등받이가 사람 뒤라 덧그리지 않음
                var back = cpl.back ? null : ChairBackSprite(chair.sr.sprite);
                if (back != null)
                {
                    chair.seatFront = NewSprite(chair.transform, "ChairBack", back, chair.transform.position);
                    chair.seatFront.transform.localScale = Vector3.one; // 부모(의자)가 뒤집히면 같이 뒤집힘
                    chair.seatFront.sortingOrder = chair.sr.sortingOrder + 2;
                    chair.seatFront.enabled = false; // 앉아 있을 때만
                }
                else if (!cpl.back) chair.seatOrder = chair.sr.sortingOrder - 1; // 그림을 못 나누면 의자 전체 뒤에
            }
            if (placed.TryGetValue("desk", out var desk) && TryGetProp("desk", out var deskProp))
            {
                var dpl = _placed["desk"];
                // 의자가 책상 바로 앞에서 책상을 보고 있으면 의자에 앉아서 컴퓨터를 씁니다
                if (chair != null)
                {
                    var cpl = _placed["chair"];
                    bool facesDesk = cpl.front == Opposite(dpl.front);
                    if (facesDesk && IsFrontCell(dpl, new Vector2Int(cpl.c0, cpl.r0)))
                    {
                        chair.use = FurnitureUse.Computer;
                        desk.hasSeat = true;
                        desk.seatPos = chair.seatPos;
                        desk.seatOrder = chair.seatOrder;
                        desk.seatFront = chair.seatFront;
                        desk.faceDir = chair.faceDir;
                        desk.standCell = chair.standCell;
                    }
                }
                // 모니터 불빛 (쓸 때만 켜짐)
                desk.glow = PointLight(desk.transform, ArtLocal(deskProp, dpl, 0.2f, 0f) + new Vector2(0f, 0.75f), new Color(0.75f, 0.88f, 1f), 1.3f, 0.3f);
                desk.glow.enabled = false;
                // 모니터 화면 (쓸 때 코딩 / 방송 / 채팅 화면이 나옴)
                desk.screen = MonitorScreen.Create(desk.sr, desk.glow);
                if (desk.screen != null) desk.screen.hidden = dpl.back; // 뒷모습: 화면은 안 보이고 불빛만
                if (chair != null && chair.use == FurnitureUse.Computer) chair.screen = desk.screen;
            }
            return bed;
        }

        /// <summary>의자에 앉았을 때 발 위치를 의자 칸 가운데에서 얼마나 올릴지 (유닛).</summary>
        const float ChairSeatLift = 0.12f;

        /// <summary>의자 그림에서 등받이(와 앞다리)가 있는 왼쪽 부분의 오른쪽 끝 열 (픽셀).</summary>
        const int ChairBackMaxX = 26;

        /// <summary>의자 그림에서 등받이 쪽만 남긴 그림 (앉은 주인공 앞에 덧그림).</summary>
        static Sprite ChairBackSprite(Sprite chair)
        {
            if (chair == null || !chair.texture.isReadable) return null;
            var r = chair.textureRect;
            int w = (int)r.width, h = (int)r.height;
            var px = chair.texture.GetPixels32();
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var outPx = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x <= Mathf.Min(ChairBackMaxX, w - 1); x++)
                    outPx[y * w + x] = px[((int)r.y + y) * chair.texture.width + (int)r.x + x];
            tex.SetPixels32(outPx);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(chair.pivot.x / w, chair.pivot.y / h), chair.pixelsPerUnit, 0, SpriteMeshType.FullRect);
        }

        static Furniture AddFurniture(SpriteRenderer sr, string item, FurnitureUse use, Placement pl, bool sideFirst, IsoRoom room)
        {
            var f = sr.gameObject.AddComponent<Furniture>();
            f.item = item;
            f.use = use;
            f.sr = sr;
            // 앞면(침대는 옆면) 둘레에서 걸어갈 수 있는 첫 칸에 서서 가구 쪽을 봅니다
            var cands = StandCandidates(pl, sideFirst);
            // 화분·스탠드는 어느 쪽에서 써도 같으니, 가구를 보며 뒷모습이 되는 칸(물 주는 팔을 그릴 수 있음)부터
            if (use == FurnitureUse.Water || use == FurnitureUse.Lamp)
            {
                var north = cands.FindAll(x => x.face.StartsWith("north"));
                cands.RemoveAll(x => x.face.StartsWith("north"));
                cands.InsertRange(0, north);
            }
            f.standCell = room.NearestWalkable(cands[0].cell);
            f.faceDir = cands[0].face;
            foreach (var (cell, face) in cands)
            {
                if (!room.IsWalkable(cell)) continue;
                f.standCell = cell;
                f.faceDir = face;
                break;
            }
            return f;
        }

        /// <summary>앉았을 때 바라보는 방향 = 의자 앞면 방향.</summary>
        static string SitFacing(Side front) => front == Side.NE ? "north-east" : front == Side.NW ? "north-west" : front == Side.SW ? "south-west" : "south-east";

        static bool IsFrontCell(Placement pl, Vector2Int cell)
        {
            switch (pl.front)
            {
                case Side.SW: return cell.y == pl.r0 + pl.rows && cell.x >= pl.c0 && cell.x < pl.c0 + pl.cols;
                case Side.NE: return cell.y == pl.r0 - 1 && cell.x >= pl.c0 && cell.x < pl.c0 + pl.cols;
                case Side.SE: return cell.x == pl.c0 + pl.cols && cell.y >= pl.r0 && cell.y < pl.r0 + pl.rows;
                default: return cell.x == pl.c0 - 1 && cell.y >= pl.r0 && cell.y < pl.r0 + pl.rows;
            }
        }

        /// <summary>
        /// 산 가구마다 자리를 정합니다: 저장된(옮긴) 자리 → 기본 자리 → 기본 자리에서 가까운 빈 자리 순서.
        /// </summary>
        static void ResolvePlacements()
        {
            _placed.Clear();
            var pending = new List<Prop>();
            foreach (var p in Props)
            {
                if (!Has(p.item)) continue;
                var s = GM?.GetPlacement(p.item);
                int rot = s != null ? MakeRot(s.flip, s.back) : 0;
                if (s != null && CanPlace(p.item, s.c, s.r, rot)) _placed[p.item] = MakePlacement(p, s.c, s.r, rot);
                else pending.Add(p);
            }
            foreach (var p in pending)
            {
                if (CanPlace(p.item, p.c0, p.r0, 0)) { _placed[p.item] = MakePlacement(p, p.c0, p.r0, 0); continue; }
                if (FindFreeSpot(p.item, p.c0, p.r0, 0, out var c, out var r, out var rot))
                    _placed[p.item] = MakePlacement(p, c, r, rot);
            }
        }

        /// <summary>(c0, r0) 에서 가까운 순서로 놓을 수 있는 자리를 찾습니다 (같은 방향 먼저, 안 되면 90도 돌려서).</summary>
        public static bool FindFreeSpot(string item, int c0, int r0, int rot, out int c, out int r, out int outRot)
        {
            c = c0; r = r0; outRot = rot;
            if (_room == null) return false;
            for (int pass = 0; pass < 2; pass++)
            {
                int f = pass == 0 ? rot : rot ^ 1;
                for (int d = 0; d < _room.width + _room.height; d++)
                    for (int dc = -d; dc <= d; dc++)
                        for (int dr = -d; dr <= d; dr++)
                        {
                            if (Mathf.Abs(dc) + Mathf.Abs(dr) != d) continue;
                            if (!CanPlace(item, c0 + dc, r0 + dr, f)) continue;
                            c = c0 + dc; r = r0 + dr; outRot = f;
                            return true;
                        }
            }
            return false;
        }

        /// <summary>
        /// 잘 수 있는 침대. 앞모습: 침대 → 머리(+1) → 볼록한 이불(+2).
        /// 뒷모습(머리판이 카메라 쪽): 같은 순서에 반투명 머리판(+4)을 덧그림 (거꾸로 누운 얼굴이 머리판 너머로 비쳐 보임).
        /// </summary>
        static Bed MakeBed(SpriteRenderer bedSr, Vector2 pivotPx, Vector2Int sideCell, bool flip, bool back)
        {
            var bed = bedSr.gameObject.AddComponent<Bed>();
            var tex = bedSr.sprite.texture;
            // 베개 픽셀 (왼쪽 위 기준) → 침대 로컬 → 월드 (침대가 뒤집혔으면 같이 뒤집힘)
            var headPx = back ? BedBackChinPx : BedPillowPx;
            Vector2 local = new Vector2(headPx.x + 0.5f - pivotPx.x, tex.height - headPx.y - 0.5f - pivotPx.y) / Art.PPU;
            bed.headPos = bedSr.transform.TransformPoint(local);
            bed.sortingOrder = bedSr.sortingOrder;
            bed.sideCell = sideCell;
            bed.flip = flip;
            bed.back = back;

            // 이불 덮개: 몸이 들어간 자리가 볼록하게 솟은 그림
            // 숨쉬는 동안 이불이 들썩이게 들이쉰 정도마다 그림을 만들어 둡니다 (첫 그림 = 내쉼)
            var blanketFrames = back
                ? Bed.MakeMoundFrames(Art.Load("bed_blanket_back", pivotPx), BedBackChinPx, true)
                : Bed.MakeMoundFrames(Art.Load("bed_blanket", pivotPx), BedPillowPx, false);
            var blanketSprite = blanketFrames[0];
            if (blanketSprite != null) bed.blanketFrames = blanketFrames;
            // 누워서 핸드폰 볼 때 (앞모습 침대): 이불 밖으로 꺼낸 팔 자리가 살짝 들린 이불.
            // 핸드폰 보는 얼굴은 카메라 쪽(침대 앞쪽)을 보니 팔도 침대 앞쪽(+1)으로 꺼냄.
            if (blanketSprite != null)
                bed.phoneFrames = Bed.MakeMoundFrames(Art.Load(back ? "bed_blanket_back" : "bed_blanket", pivotPx),
                    back ? BedBackChinPx : BedPillowPx, back, back ? 0 : 1);   // 뒷모습은 팔 그림이 이불 윗단에서 바로 나와 들린 자리 없음 (들면 윗단이 들쭉날쭉)
            if (blanketSprite != null)
            {
                var b = NewSprite(bedSr.transform, "Blanket", blanketSprite, bedSr.transform.position);
                b.transform.localScale = Vector3.one;
                b.sortingOrder = bed.sortingOrder + 2;
                b.enabled = false;
                bed.blanket = b;
            }
            if (back)
            {
                var hb = Art.Load("bed_headboard_back", pivotPx);
                if (hb != null)
                {
                    var h = NewSprite(bedSr.transform, "Headboard", hb, bedSr.transform.position);
                    h.transform.localScale = Vector3.one;
                    h.sortingOrder = bed.sortingOrder + 4;
                    h.color = new Color(1f, 1f, 1f, HeadboardSeeThrough);   // 높은 머리판 너머로 누운 얼굴이 비쳐 보이게
                    h.enabled = false;
                    bed.headboard = h;
                }
            }
            return bed;
        }

        static void SetupGlobalLight()
        {
            // 전체 조명: 그림 색 그대로 (차분한 파스텔이 누렇게 뜨지 않게 흰빛)
            foreach (var l in Object.FindObjectsByType<Light2D>(FindObjectsSortMode.None))
            {
                if (l.lightType == Light2D.LightType.Global)
                {
                    l.intensity = 1f;
                    l.color = Color.white;
                }
            }
        }

        /// <summary>가구에 붙는 점 조명. local: 가구 transform 기준 위치 (가구가 뒤집히면 같이 뒤집힘).</summary>
        static Light2D PointLight(Transform root, Vector2 local, Color color, float radius, float intensity)
        {
            var go = new GameObject("WarmLight");
            go.transform.SetParent(root, false);
            go.transform.localPosition = local;
            var light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.pointLightOuterRadius = radius;
            light.pointLightInnerRadius = radius * 0.2f;
            return light;
        }

        static CharacterWander SpawnHero(Transform root, IsoRoom room)
        {
            var hero = new GameObject("Hero");
            hero.transform.SetParent(root);
            hero.transform.position = room.CellToWorld(room.NearestWalkable(new Vector2Int(4, 4)));

            var visual = new GameObject("Visual").transform;
            visual.SetParent(hero.transform, false);
            var sr = visual.gameObject.AddComponent<SpriteRenderer>();

            // PixelLab 주인공 그림이 있으면 8방향, 없으면 임시 도트
            var set = HeroSpriteSet.Load();
            sr.sprite = set != null ? set.Idle(HeroSpriteSet.FrontDir) : PixelSprites.Hero;
            float h = set != null ? set.Height * 0.8f : 1f;

            var col = hero.AddComponent<BoxCollider2D>();
            col.offset = new Vector2(0f, h * 0.5f);
            col.size = new Vector2(0.75f, h);

            var wander = hero.AddComponent<CharacterWander>();
            wander.room = room;
            wander.visual = visual;
            wander.body = sr;
            wander.sprites = set;
            return wander;
        }

        static SpriteRenderer NewSprite(Transform parent, string name, Sprite sprite, Vector2 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            return sr;
        }
    }
}
