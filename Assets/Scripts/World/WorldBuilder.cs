using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering.Universal;

namespace PhotoIdle
{
    /// <summary>
    /// 아이소메트릭 방(바닥 타일, 뒷벽, 앞쪽 낮은 담, 가구)과 따뜻한 조명, 주인공을 만듭니다.
    /// 그림은 Assets/Resources/Art 에 있는 PixelLab 도트를 씁니다.
    /// </summary>
    public static class WorldBuilder
    {
        const int RoomW = 12;
        const int RoomH = 10;
        const int BackWallLevels = 3;   // 뒷벽 높이 (블록 1개 = 16px)
        const int FloorOrder = -32000;

        /// <summary>가구 한 개: 그림 이름, 놓을 칸(소수 가능), 막을 칸들.</summary>
        struct Prop
        {
            public string art;
            public Vector2 cell;
            public Vector2Int[] blocks;
            public int footLift;
            public bool onFloor;      // 러그처럼 바닥에 깔리는 것
            public bool candle;       // 위에 촛불 조명

            public Prop(string art, float c, float r, int footLift, bool candle, params Vector2Int[] blocks)
            {
                this.art = art;
                cell = new Vector2(c, r);
                this.blocks = blocks;
                this.footLift = footLift;
                this.candle = candle;
                onFloor = false;
            }
        }

        static Vector2Int V(int c, int r) => new Vector2Int(c, r);

        /// <summary>2×2 칸을 차지하는 가구(칸 c..c+1, r..r+1의 가운데에 놓임).</summary>
        static Prop Big(string art, int c, int r, bool candle = false, int footLift = 6) =>
            new Prop(art, c + 0.5f, r + 0.5f, footLift, candle, V(c, r), V(c + 1, r), V(c, r + 1), V(c + 1, r + 1));

        static readonly Prop[] Props =
        {
            // 안쪽 벽 쪽
            new Prop("counter", 8f, 0.5f, 10, true, V(6, 0), V(7, 0), V(8, 0), V(9, 0), V(7, 1), V(8, 1), V(9, 1)),
            new Prop("shelf",   3f, 0f,   3, false, V(3, 0)),
            new Prop("board",   0f, 3f,   3, false, V(0, 3)),
            new Prop("barrels", 0f, 8.5f, 4, false, V(0, 8), V(0, 9)),

            // 테이블과 의자
            Big("table", 3, 4, true),
            Big("table", 8, 4, true),
            Big("table", 5, 7, true),
            new Prop("stool", 2f, 5f, 2, false, V(2, 5)),
            new Prop("stool", 7f, 5f, 2, false, V(7, 5)),
            new Prop("stool", 10f, 4f, 2, false, V(10, 4)),
            new Prop("stool", 7f, 8f, 2, false, V(7, 8)),
        };

        public static CharacterWander Build()
        {
            var root = new GameObject("World").transform;

            var room = root.gameObject.AddComponent<IsoRoom>();
            room.Init(RoomW, RoomH, Vector2.zero);
            room.origin = -room.Center + new Vector2(0f, -0.75f); // 방 가운데가 화면 가운데보다 살짝 아래 (벽이 위로 솟아 있으니)

            SetupCamera();
            BuildFloor(root, room);
            BuildWalls(root, room);
            BuildProps(root, room);
            SetupLights(root, room);

            return SpawnHero(root, room);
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
            cam.backgroundColor = new Color(0.13f, 0.09f, 0.07f);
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
            // floor.png: 윗면 마름모의 가운데가 왼쪽 아래 기준 (16, 13) 픽셀
            var sprite = Art.Load("floor", new Vector2(16, 13));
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
            // wall.png: 아랫면 마름모의 가운데가 (16, 7) 픽셀, 블록 하나 높이 16px
            var sprite = Art.Load("wall", new Vector2(16, 7));
            if (sprite == null) return;

            var walls = new GameObject("Walls").transform;
            walls.SetParent(root);
            int W = room.width, H = room.height;

            // 뒷벽: 오른쪽 위 (r = -1), 왼쪽 위 (c = -1)
            for (int c = -1; c <= W; c++) WallColumn(walls, room, sprite, c, -1, BackWallLevels);
            for (int r = 0; r <= H; r++) WallColumn(walls, room, sprite, -1, r, BackWallLevels);

            // 앞쪽 낮은 담: 오른쪽 아래 (c = W), 왼쪽 아래 (r = H)
            for (int r = 0; r <= H; r++) WallColumn(walls, room, sprite, W, r, 1);
            for (int c = 0; c < W; c++) WallColumn(walls, room, sprite, c, H, 1);
        }

        static void WallColumn(Transform parent, IsoRoom room, Sprite sprite, int c, int r, int levels)
        {
            Vector2 ground = room.CellToWorld(c, r);
            int baseOrder = IsoRoom.SortOrder(ground.y);
            for (int k = 0; k < levels; k++)
            {
                var sr = NewSprite(parent, $"Wall_{c}_{r}_{k}", sprite, ground + new Vector2(0f, k * 0.5f));
                sr.sortingOrder = baseOrder + k;
            }
        }

        static void BuildProps(Transform root, IsoRoom room)
        {
            var props = new GameObject("Props").transform;
            props.SetParent(root);

            // 가운데 러그 (밟고 지나갈 수 있음)
            var rug = NewSprite(props, "Rug", Art.IsoRug(4, 3), room.CellToWorld(4, 2));
            rug.sortingOrder = FloorOrder + 500;

            foreach (var p in Props)
            {
                foreach (var b in p.blocks) room.Block(b);

                var sprite = Art.LoadStanding(p.art, p.footLift);
                if (sprite == null) continue;

                Vector2 pos = room.CellToWorld(p.cell.x, p.cell.y);
                var sr = NewSprite(props, p.art, sprite, pos);
                sr.sortingOrder = p.onFloor ? FloorOrder + 500 : IsoRoom.SortOrder(pos.y);
            }
        }

        static void SetupLights(Transform root, IsoRoom room)
        {
            // 전체 조명은 조금 어둡고 따뜻하게
            foreach (var l in Object.FindObjectsByType<Light2D>(FindObjectsSortMode.None))
            {
                if (l.lightType == Light2D.LightType.Global)
                {
                    l.intensity = 0.6f;
                    l.color = new Color(1f, 0.86f, 0.72f);
                }
            }

            // 촛불이 있는 가구 위에 작은 빛
            foreach (var p in Props)
                if (p.candle)
                    PointLight(root, room.CellToWorld(p.cell.x, p.cell.y) + new Vector2(0f, 0.6f),
                        new Color(1f, 0.72f, 0.38f), 2.6f, 0.9f);

            // 천장 샹들리에 느낌의 큰 빛
            PointLight(root, room.CellToWorld(4f, 3f), new Color(1f, 0.8f, 0.55f), 5f, 0.55f);
            PointLight(root, room.CellToWorld(8f, 7f), new Color(1f, 0.8f, 0.55f), 5f, 0.55f);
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
            hero.transform.position = room.CellToWorld(room.NearestWalkable(new Vector2Int(5, 3)));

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
