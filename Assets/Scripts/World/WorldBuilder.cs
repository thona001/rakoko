using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;

namespace PhotoIdle
{
    /// <summary>
    /// 아이소메트릭 현대식 방(원목 마루, 벽지 벽, 앞쪽 낮은 벽, 침대·컴퓨터 책상)과 조명, 주인공을 만듭니다.
    /// 바닥·벽은 ArtSource/make_room_tiles.ps1 로 직접 그린 도트, 가구는 PixelLab 도트입니다.
    /// </summary>
    public static class WorldBuilder
    {
        const int RoomW = 10;
        const int RoomH = 8;
        const int BackWallLevels = 3;   // 뒷벽 높이 (블록 1개 = 16px)
        const int FloorOrder = -32000;

        /// <summary>
        /// 가구 한 개: 그림 이름과 바닥에서 차지하는 칸 범위 (c0..c1, r0..r1).
        /// 그림의 가장 아래 픽셀(앞쪽 꼭짓점)을 차지한 칸들의 앞쪽 꼭짓점에 맞춰 놓습니다.
        /// mirror 면 좌우 반전 (오른쪽 뒷벽용 그림을 왼쪽 뒷벽에 쓸 때).
        /// </summary>
        struct Prop
        {
            public string art;
            public int c0, r0, c1, r1;
            public bool mirror;

            public Prop(string art, int c0, int r0, int c1, int r1, bool mirror = false)
            {
                this.art = art;
                this.c0 = c0; this.r0 = r0; this.c1 = c1; this.r1 = r1;
                this.mirror = mirror;
            }

            public Vector2 Center => new Vector2((c0 + c1) * 0.5f, (r0 + r1) * 0.5f);
        }

        // 칸 방향: c+ = 화면 오른쪽 아래, r+ = 화면 왼쪽 아래.
        // 오른쪽 뒷벽은 r = -1 줄, 왼쪽 뒷벽은 c = -1 줄입니다.
        static readonly Prop[] Props =
        {
            new Prop("bed",        6, 0, 7, 2),          // 머리판을 오른쪽 뒷벽에 붙임
            new Prop("nightstand", 8, 0, 8, 0),          // 침대 머리맡 스탠드
            new Prop("desk",       1, 0, 2, 0),          // 컴퓨터 책상 (오른쪽 뒷벽)
            new Prop("chair",      1, 1, 1, 1),          // 책상을 바라보는 의자
            new Prop("bookshelf",  0, 3, 0, 4, true),    // 왼쪽 뒷벽 책장
            new Prop("plant",      0, 0, 0, 0),          // 구석 화분
            new Prop("plant",      4, 0, 4, 0),          // 창문 아래 화분
        };

        // 창문 (블록 2개 너비, 둘째·셋째 단): 오른쪽 뒷벽 c = 3..4, 왼쪽 뒷벽 r = 5..6
        static readonly Vector2Int[] WindowsRightWall = { new Vector2Int(3, -1) };
        static readonly Vector2Int[] WindowsLeftWall = { new Vector2Int(-1, 5) };

        // 침대 그림(bed.png)에서 잘 때 턱이 놓일 픽셀 (왼쪽 위 기준) — ArtSource/make_bed_blanket.ps1 의 이불 선 위
        static readonly Vector2 BedPillowPx = new Vector2(64f, 33f);
        static readonly Vector2Int BedSideCell = new Vector2Int(5, 1);

        public static CharacterWander Build()
        {
            var root = new GameObject("World").transform;

            var room = root.gameObject.AddComponent<IsoRoom>();
            room.Init(RoomW, RoomH, Vector2.zero);
            room.origin = -room.Center + new Vector2(0f, -0.75f); // 방 가운데가 화면 가운데보다 살짝 아래 (벽이 위로 솟아 있으니)

            SetupCamera();
            BuildFloor(root, room);
            BuildWalls(root, room);
            var bed = BuildProps(root, room);
            SetupLights(root, room);

            var hero = SpawnHero(root, room);
            hero.bed = bed;
            return hero;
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
            cam.backgroundColor = new Color(0.21f, 0.16f, 0.2f); // Sprout Lands 팔레트의 진한 자두색 계열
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

        static void BuildFloor(Transform root, IsoRoom room)
        {
            // floor_modern.png: 윗면 마름모의 가운데가 왼쪽 아래 기준 (16, 13) 픽셀
            var sprite = Art.Load("floor_modern", new Vector2(16, 13));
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

        static void BuildWalls(Transform root, IsoRoom room)
        {
            // wall_modern.png (32x34): 아랫면 마름모의 가운데가 (16, 9) 픽셀, 블록 하나 높이 16px
            // wall_modern_base.png: 같은 모양에 흰 걸레받이 (맨 아랫단)
            var sprite = Art.Load("wall_modern", new Vector2(16, 9));
            var baseSprite = Art.Load("wall_modern_base", new Vector2(16, 9)) ?? sprite;
            if (sprite == null) return;

            var walls = new GameObject("Walls").transform;
            walls.SetParent(root);
            int W = room.width, H = room.height;

            // 창문 벽 (L: 왼쪽 면에 창문 = 오른쪽 뒷벽, R: 오른쪽 면에 창문 = 왼쪽 뒷벽).
            // 창문 하나는 블록 2개 너비 (a, b) × 2단 (lo = 둘째 단, hi = 셋째 단)
            Sprite[] Win(string side, string part) => new[]
            {
                Art.Load($"wall_window_{side}_lo_{part}", new Vector2(16, 9)),
                Art.Load($"wall_window_{side}_hi_{part}", new Vector2(16, 9)),
            };
            var winLa = Win("L", "a"); var winLb = Win("L", "b");
            var winRa = Win("R", "a"); var winRb = Win("R", "b");

            // 뒷벽: 오른쪽 위 (r = -1), 왼쪽 위 (c = -1)
            for (int c = -1; c <= W; c++)
            {
                Sprite[] win = null;
                foreach (var w in WindowsRightWall)
                    if (c == w.x) win = winLa; else if (c == w.x + 1) win = winLb;
                WallColumn(walls, room, sprite, baseSprite, c, -1, BackWallLevels, win);
            }
            for (int r = 0; r <= H; r++)
            {
                Sprite[] win = null;
                foreach (var w in WindowsLeftWall)
                    if (r == w.y) win = winRa; else if (r == w.y + 1) win = winRb;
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
            var rug = NewSprite(props, "Rug", Art.IsoRug(4, 3, Art.RugStyle.Modern), room.CellToWorld(3, 3));
            rug.sortingOrder = FloorOrder + 500;

            foreach (var p in Props)
            {
                for (int c = p.c0; c <= p.c1; c++)
                    for (int r = p.r0; r <= p.r1; r++)
                        room.Block(new Vector2Int(c, r));

                var sprite = Art.LoadBottom(p.art, out var pivotPx);
                if (sprite == null) continue;

                // 그림의 가장 아래 픽셀 = 차지한 칸들의 앞쪽 꼭짓점
                Vector2 pos = room.CellToWorld(p.c1 + 0.5f, p.r1 + 0.5f);
                var sr = NewSprite(props, p.art, sprite, pos);
                sr.flipX = p.mirror;
                // 정렬은 차지한 칸들의 가운데 기준 (앞쪽 꼭짓점 기준이면 옆에 선 주인공보다 늘 앞에 그려짐)
                sr.sortingOrder = IsoRoom.SortOrder(room.CellToWorld(p.Center.x, p.Center.y).y);

                if (p.art == "bed" && bed == null)
                    bed = MakeBed(sr, pivotPx, room);
            }
            return bed;
        }

        static Bed MakeBed(SpriteRenderer bedSr, Vector2 pivotPx, IsoRoom room)
        {
            var bed = bedSr.gameObject.AddComponent<Bed>();
            var tex = bedSr.sprite.texture;
            // 베개 픽셀 (왼쪽 위 기준) → 월드
            Vector2 local = new Vector2(BedPillowPx.x + 0.5f - pivotPx.x, tex.height - BedPillowPx.y - 0.5f - pivotPx.y) / Art.PPU;
            if (bedSr.flipX) local.x = -local.x;
            bed.headPos = (Vector2)bedSr.transform.position + local;
            bed.sortingOrder = bedSr.sortingOrder;
            bed.sideCell = room.NearestWalkable(BedSideCell);

            var blanketSprite = Art.Load("bed_blanket", pivotPx);
            if (blanketSprite != null)
            {
                var b = NewSprite(bedSr.transform, "Blanket", blanketSprite, bedSr.transform.position);
                b.flipX = bedSr.flipX;
                b.sortingOrder = bed.sortingOrder + 2;
                b.enabled = false;
                bed.blanket = b;
            }
            return bed;
        }

        static void SetupLights(Transform root, IsoRoom room)
        {
            // 전체 조명: 파스텔 색이 그대로 보이게 밝고 살짝 따뜻하게
            foreach (var l in Object.FindObjectsByType<Light2D>(FindObjectsSortMode.None))
            {
                if (l.lightType == Light2D.LightType.Global)
                {
                    l.intensity = 0.9f;
                    l.color = new Color(1f, 0.97f, 0.92f);
                }
            }

            // 창문으로 들어오는 햇빛
            foreach (var w in WindowsRightWall)
                PointLight(root, room.CellToWorld(w.x + 0.5f, w.y + 1.6f), new Color(1f, 0.95f, 0.8f), 3f, 0.35f);
            foreach (var w in WindowsLeftWall)
                PointLight(root, room.CellToWorld(w.x + 1.6f, w.y + 0.5f), new Color(1f, 0.95f, 0.8f), 3f, 0.35f);
            // 머리맡 버섯 스탠드
            PointLight(root, room.CellToWorld(8f, 0f) + new Vector2(0f, 0.8f), new Color(1f, 0.82f, 0.5f), 2.2f, 0.45f);
            // 모니터 빛
            PointLight(root, room.CellToWorld(1.5f, 0f) + new Vector2(0f, 0.7f), new Color(0.6f, 0.9f, 1f), 1.6f, 0.35f);
        }

        static void PointLight(Transform root, Vector2 pos, Color color, float radius, float intensity)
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
