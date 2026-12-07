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
        const int RoomW = 10;
        const int RoomH = 8;
        const int BackWallLevels = 3;   // 뒷벽 높이 (블록 1개 = 16px)
        const int FloorOrder = -32000;

        /// <summary>
        /// 가구 한 개 (ArtSource/make_furniture.ps1 로 그린 그림): 상점 id, 놓을 칸 (c0, r0) 과 바닥 크기 (u = c 방향, v = r 방향, 픽셀, 한 칸 = 16).
        /// 그림은 바닥이 정확히 칸 (c0, r0) 의 뒤쪽 꼭짓점에서 시작하도록 그려져 있어서 벽을 뚫지 않습니다.
        /// </summary>
        struct Prop
        {
            public string item, art;
            public int c0, r0, u, v;

            public Prop(string item, string art, int c0, int r0, int u = 16, int v = 16)
            {
                this.item = item; this.art = art;
                this.c0 = c0; this.r0 = r0; this.u = u; this.v = v;
            }

            public int Cols => Mathf.CeilToInt(u / 16f);
            public int Rows => Mathf.CeilToInt(v / 16f);
            /// <summary>그림에서 바닥 앞쪽 꼭짓점 픽셀 (왼쪽 아래 기준, 그림 여백 8px).</summary>
            public Vector2 PivotPx => new Vector2(8 + u, 8);
            /// <summary>바닥 앞쪽 꼭짓점의 칸 좌표.</summary>
            public Vector2 FrontCorner => new Vector2(c0 - 0.5f + u / 16f, r0 - 0.5f + v / 16f);
            public Vector2 Center => new Vector2(c0 - 0.5f + u / 32f, r0 - 0.5f + v / 32f);
        }

        // 칸 방향: c+ = 화면 오른쪽 아래, r+ = 화면 왼쪽 아래.
        // 오른쪽 뒷벽은 r = -1 줄, 왼쪽 뒷벽은 c = -1 줄입니다.
        static readonly Prop[] Props =
        {
            new Prop("bed",          "bed",          6, 0, 32, 48),   // 머리판을 오른쪽 뒷벽에 붙임 (2 x 3칸)
            new Prop("lamp",         "nightstand",   8, 0),           // 침대 머리맡 버섯 스탠드
            new Prop("desk",         "desk",         1, 0, 32, 16),   // 컴퓨터 책상 (오른쪽 뒷벽, 2 x 1칸)
            new Prop("chair",        "chair",        1, 1),           // 책상을 바라보는 의자
            new Prop("bookshelf",    "bookshelf",    0, 3, 11, 32),   // 왼쪽 뒷벽 책장 (얇게, 2칸)
            new Prop("plant",        "plant",        4, 0),           // 창문 아래 화분 (침대에 가리지 않는 칸)
            new Prop("plant_flower", "plant_flower", 3, 0),           // 창문 아래 꽃 화분
        };

        /// <summary>상점 카드에 보여줄 가구 그림 (방에 놓을 때와 같은 피벗).</summary>
        public static Sprite PreviewSprite(string item)
        {
            if (item == "rug") return Art.IsoRug(4, 3, Art.RugStyle.Modern);
            foreach (var p in Props) if (p.item == item) return Art.Load(p.art, p.PivotPx);
            return null;
        }

        // 창문 (블록 2개 너비, 둘째·셋째 단): 오른쪽 뒷벽 c = 3..4, 왼쪽 뒷벽 r = 5..6
        static readonly Vector2Int WindowRightWall = new Vector2Int(3, -1);
        static readonly Vector2Int WindowLeftWall = new Vector2Int(-1, 5);

        // 침대 그림(bed.png)에서 잘 때 턱이 놓일 픽셀 (왼쪽 위 기준).
        // make_furniture.ps1 이 알려 주는 이불 윗단 가운데 (56, 38) 에서 얼굴이 이불에 덜 묻히게 조금 위·오른쪽으로
        static readonly Vector2 BedPillowPx = new Vector2(58f, 33f);
        static readonly Vector2Int BedSideCell = new Vector2Int(5, 1);

        // 침대가 없을 때 졸러 가는 신문지 자리
        static readonly Vector2Int NewspaperCell = new Vector2Int(5, 4);

        static Transform _root, _contents;
        static IsoRoom _room;
        static CharacterWander _hero;

        static GameManager GM => GameManager.I;
        static bool Has(string item) => GM != null && GM.Owns(item);

        public static CharacterWander Build()
        {
            _root = new GameObject("World").transform;

            _room = _root.gameObject.AddComponent<IsoRoom>();
            _room.Init(RoomW, RoomH, Vector2.zero);
            _room.origin = -_room.Center + new Vector2(0f, -0.75f); // 방 가운데가 화면 가운데보다 살짝 아래 (벽이 위로 솟아 있으니)

            SetupCamera();
            SetupGlobalLight();
            BuildContents();

            _hero = SpawnHero(_root, _room);
            _hero.SetRestSpots(_bed, Has("bed") ? (Vector2Int?)null : NewspaperCell);

            if (GM != null)
            {
                GM.RoomChanged -= Rebuild;
                GM.RoomChanged += Rebuild;
            }
            return _hero;
        }

        /// <summary>상점에서 산 것이 바뀌면 방 안을 통째로 다시 만듭니다. 주인공은 자고 있었다면 깨워서 비어 있는 칸으로 옮깁니다.</summary>
        public static void Rebuild()
        {
            if (_room == null) return;
            _hero?.PrepareForRebuild();
            Object.Destroy(_contents.gameObject);
            _room.ClearBlocks();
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
            BuildWalls(_contents, _room, wall);
            _bed = BuildProps(_contents, _room);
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

        static void BuildWalls(Transform root, IsoRoom room, ShopItem style)
        {
            // wall_modern.png (32x34): 아랫면 마름모의 가운데가 (16, 9) 픽셀, 블록 하나 높이 16px
            // wall_modern_base.png: 같은 모양에 흰 걸레받이 (맨 아랫단)
            var sprite = WallSprite(style);
            var baseSprite = WallSprite(style, "wall_modern_base") ?? sprite;
            if (sprite == null) return;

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
            bool winRight = Has("window_right"), winLeft = Has("window_left");
            var winLa = winRight ? Win("L", "a") : null; var winLb = winRight ? Win("L", "b") : null;
            var winRa = winLeft ? Win("R", "a") : null; var winRb = winLeft ? Win("R", "b") : null;

            // 뒷벽: 오른쪽 위 (r = -1), 왼쪽 위 (c = -1)
            for (int c = -1; c <= W; c++)
            {
                Sprite[] win = c == WindowRightWall.x ? winLa : c == WindowRightWall.x + 1 ? winLb : null;
                WallColumn(walls, room, sprite, baseSprite, c, -1, BackWallLevels, win);
            }
            for (int r = 0; r <= H; r++)
            {
                Sprite[] win = r == WindowLeftWall.y ? winRa : r == WindowLeftWall.y + 1 ? winRb : null;
                WallColumn(walls, room, sprite, baseSprite, -1, r, BackWallLevels, win);
            }

            // 앞쪽 낮은 벽: 오른쪽 아래 (c = W), 왼쪽 아래 (r = H)
            for (int r = 0; r <= H; r++) WallColumn(walls, room, sprite, baseSprite, W, r, 1, null);
            for (int c = 0; c < W; c++) WallColumn(walls, room, sprite, baseSprite, c, H, 1, null);
        }

        static void WallColumn(Transform parent, IsoRoom room, Sprite sprite, Sprite baseSprite, int c, int r, int levels, Sprite[] window)
        {
            Vector2 ground = room.CellToWorld(c, r);
            int baseOrder = IsoRoom.SortOrder(ground.y);
            for (int k = 0; k < levels; k++)
            {
                var s = k == 0 ? baseSprite : sprite;
                if (window != null && k >= 1 && k <= 2 && window[k - 1] != null) s = window[k - 1];
                var sr = NewSprite(parent, $"Wall_{c}_{r}_{k}", s, ground + new Vector2(0f, k * 0.5f));
                sr.sortingOrder = baseOrder + k;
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
                var rug = NewSprite(props, "Rug", Art.IsoRug(4, 3, Art.RugStyle.Modern), room.CellToWorld(3, 3));
                rug.sortingOrder = FloorOrder + 500;
            }

            // 침대가 생기기 전까지 바닥에 깔린 신문지 (여기서 졸아요)
            if (!Has("bed"))
            {
                var paper = NewSprite(props, "Newspaper", Art.Newspaper(1.7f, 1.2f), room.CellToWorld(NewspaperCell.x - 0.85f, NewspaperCell.y - 0.6f));
                paper.sortingOrder = FloorOrder + 501;
                var nf = AddFurniture(paper, "newspaper", FurnitureUse.Nap, NewspaperCell, HeroSpriteSet.FrontDir, room);
                nf.standCell = NewspaperCell; // 신문지 칸은 막히지 않음
            }

            var placed = new Dictionary<string, Furniture>();

            foreach (var p in Props)
            {
                if (!Has(p.item)) continue;
                for (int c = p.c0; c < p.c0 + p.Cols; c++)
                    for (int r = p.r0; r < p.r0 + p.Rows; r++)
                        room.Block(new Vector2Int(c, r));

                var pivotPx = p.PivotPx;
                var sprite = Art.Load(p.art, pivotPx);
                if (sprite == null) continue;

                var sr = NewSprite(props, p.art, sprite, room.CellToWorld(p.FrontCorner.x, p.FrontCorner.y));
                // 정렬은 차지한 바닥의 가운데 기준 (앞쪽 꼭짓점 기준이면 옆에 선 주인공보다 늘 앞에 그려짐)
                sr.sortingOrder = IsoRoom.SortOrder(room.CellToWorld(p.Center.x, p.Center.y).y);

                if (p.item == "bed" && bed == null)
                    bed = MakeBed(sr, pivotPx, room);

                // 쓰는 법: 서는 칸은 가구 바로 앞 (오른쪽 뒷벽 가구는 r+1 줄에서 북동쪽을 보고, 왼쪽 뒷벽 책장은 c+1 줄에서 북서쪽을 봄)
                const string NE = "north-east", NW = "north-west";
                Furniture f = null;
                switch (p.item)
                {
                    case "bed":          f = AddFurniture(sr, p.item, FurnitureUse.Sleep, BedSideCell, HeroSpriteSet.FrontDir, room); f.bed = bed; break;
                    case "desk":         f = AddFurniture(sr, p.item, FurnitureUse.Computer, new Vector2Int(1, 1), NE, room); break;
                    case "chair":        f = AddFurniture(sr, p.item, FurnitureUse.Sit, new Vector2Int(2, 1), NE, room); break;
                    case "plant":
                    case "plant_flower": f = AddFurniture(sr, p.item, FurnitureUse.Water, new Vector2Int(p.c0, p.r0 + 1), NE, room); break;
                    case "lamp":         f = AddFurniture(sr, p.item, FurnitureUse.Lamp, new Vector2Int(p.c0, p.r0 + 1), NE, room); break;
                    case "bookshelf":    f = AddFurniture(sr, p.item, FurnitureUse.Read, new Vector2Int(p.c0 + 1, p.r0 + 1), NW, room); break;
                }
                if (f != null) placed[p.item] = f;
            }

            // 스탠드 불빛
            if (placed.TryGetValue("lamp", out var lamp))
                lamp.glow = PointLight(lamp.transform, room.CellToWorld(8f, 0f) + new Vector2(0f, 0.8f), new Color(1f, 0.85f, 0.8f), 1.8f, 0.2f);

            // 의자: 앉는 자리 (의자 칸, 등받이 뒤에 그려서 다리가 가려짐). 책상이 있으면 의자에 앉아 컴퓨터를 씁니다
            if (placed.TryGetValue("chair", out var chair))
            {
                // 앉으면: 의자 그림(방석) → 주인공 → 등받이만 따로 그린 그림 순서로 겹쳐서, 방석 위에 앉아 등받이에 기댄 모습
                chair.hasSeat = true;
                chair.seatPos = room.CellToWorld(1, 1) + new Vector2(0f, ChairSeatLift);
                chair.seatOrder = chair.sr.sortingOrder + 1;
                var back = ChairBackSprite(chair.sr.sprite);
                if (back != null)
                {
                    chair.seatFront = NewSprite(chair.transform, "ChairBack", back, chair.transform.position);
                    chair.seatFront.sortingOrder = chair.sr.sortingOrder + 2;
                    chair.seatFront.enabled = false; // 앉아 있을 때만
                }
                else chair.seatOrder = chair.sr.sortingOrder - 1; // 그림을 못 나누면 의자 전체 뒤에
                if (placed.ContainsKey("desk")) chair.use = FurnitureUse.Computer;
            }
            if (placed.TryGetValue("desk", out var desk))
            {
                if (chair != null)
                {
                    desk.hasSeat = true;
                    desk.seatPos = chair.seatPos;
                    desk.seatOrder = chair.seatOrder;
                    desk.seatFront = chair.seatFront;
                }
                // 모니터 불빛 (쓸 때만 켜짐)
                desk.glow = PointLight(desk.transform, room.CellToWorld(1.2f, 0f) + new Vector2(0f, 0.75f), new Color(0.75f, 0.88f, 1f), 1.3f, 0.3f);
                desk.glow.enabled = false;
                // 모니터 화면 (쓸 때 코딩 / 방송 / 채팅 화면이 나옴)
                desk.screen = MonitorScreen.Create(desk.sr, desk.glow);
                if (chair != null) chair.screen = desk.screen;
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

        static Furniture AddFurniture(SpriteRenderer sr, string item, FurnitureUse use, Vector2Int stand, string face, IsoRoom room)
        {
            var f = sr.gameObject.AddComponent<Furniture>();
            f.item = item;
            f.use = use;
            f.sr = sr;
            f.standCell = room.IsWalkable(stand) ? stand : room.NearestWalkable(stand);
            f.faceDir = face;
            return f;
        }

        static Bed MakeBed(SpriteRenderer bedSr, Vector2 pivotPx, IsoRoom room)
        {
            var bed = bedSr.gameObject.AddComponent<Bed>();
            var tex = bedSr.sprite.texture;
            // 베개 픽셀 (왼쪽 위 기준) → 월드
            Vector2 local = new Vector2(BedPillowPx.x + 0.5f - pivotPx.x, tex.height - BedPillowPx.y - 0.5f - pivotPx.y) / Art.PPU;
            bed.headPos = (Vector2)bedSr.transform.position + local;
            bed.sortingOrder = bedSr.sortingOrder;
            bed.sideCell = room.NearestWalkable(BedSideCell);

            var blanketSprite = Art.Load("bed_blanket", pivotPx);
            if (blanketSprite != null)
            {
                var b = NewSprite(bedSr.transform, "Blanket", blanketSprite, bedSr.transform.position);
                b.sortingOrder = bed.sortingOrder + 2;
                b.enabled = false;
                bed.blanket = b;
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

        static Light2D PointLight(Transform root, Vector2 pos, Color color, float radius, float intensity)
        {
            var go = new GameObject("WarmLight");
            go.transform.SetParent(root);
            go.transform.position = pos;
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
