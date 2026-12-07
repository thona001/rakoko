using System.Collections.Generic;
using UnityEngine;

namespace PhotoIdle
{
    /// <summary>
    /// Resources/Art 의 도트 그림을 스프라이트로 불러옵니다. 모든 그림은 1유닛 = 32픽셀입니다.
    /// </summary>
    public static class Art
    {
        public const int PPU = 32;

        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        // 도메인 리로드 없이 플레이 모드에 다시 들어오면 static 캐시에 이전 판의 (이미 파괴된) 스프라이트가 남습니다
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() => Cache.Clear();

        /// <summary>피벗을 픽셀 좌표(왼쪽 아래 기준)로 지정해 불러옵니다. 그림이 없으면 null.</summary>
        public static Sprite Load(string name, Vector2 pivotPx, int ppu = PPU)
        {
            string key = $"{name}@{pivotPx.x},{pivotPx.y}/{ppu}";
            if (Cache.TryGetValue(key, out var s)) return s;

            var tex = Resources.Load<Texture2D>("Art/" + name);
            if (tex == null)
            {
                Debug.LogWarning($"[PhotoIdle] Resources/Art/{name}.png 이 없습니다.");
                return null;
            }
            tex.filterMode = FilterMode.Point;
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                new Vector2(pivotPx.x / tex.width, pivotPx.y / tex.height), ppu, 0, SpriteMeshType.FullRect);
            s.name = name;
            Cache[key] = s;
            return s;
        }

        /// <summary>
        /// 바닥에 서 있는 물건용: 가장 아래 불투명 픽셀에서 footLift 픽셀 위를 발 위치(피벗)로 삼습니다.
        /// 정렬 순서가 이 발 위치로 정해집니다.
        /// </summary>
        public static Sprite LoadStanding(string name, int footLift = 4)
        {
            var tex = Resources.Load<Texture2D>("Art/" + name);
            if (tex == null) return Load(name, Vector2.zero);
            return Load(name, new Vector2(tex.width / 2f, LowestOpaqueRow(tex) + footLift));
        }

        /// <summary>
        /// 바닥에 까는 아이소메트릭 러그를 코드로 그립니다. cellsC × cellsR 칸 크기, 피벗은 맨 위 꼭짓점 칸의 가운데.
        /// </summary>
        public enum RugStyle { Classic, Modern }

        public static Sprite IsoRug(int cellsC, int cellsR, RugStyle style = RugStyle.Classic)
        {
            string key = $"rug{cellsC}x{cellsR}_{style}";
            if (Cache.TryGetValue(key, out var s)) return s;

            int w = (cellsC + cellsR) * 16, h = (cellsC + cellsR) * 8;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            bool modern = style == RugStyle.Modern;
            // Classic: 붉은 페르시안 러그 / Modern: 먼지 낀 파랑 러그 (CatRoomFree 색)
            var border = modern ? new Color32(0xFA, 0xFC, 0xFE, 255) : new Color32(214, 170, 92, 255);
            var outer = modern ? new Color32(0x82, 0xA9, 0xCA, 255) : new Color32(122, 30, 26, 255);
            var inner = modern ? new Color32(0xD7, 0xE3, 0xED, 255) : new Color32(158, 44, 34, 255);
            var motif = modern ? new Color32(0xB5, 0xD8, 0xE0, 255) : new Color32(226, 176, 98, 255);

            // 각 픽셀을 칸 좌표 (u, v) ∈ [0, cellsC] × [0, cellsR] 로 되돌려 무늬를 정합니다
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fx = x + 0.5f - cellsR * 16f;  // 맨 위 꼭짓점이 x = cellsR*16
                    float fy = (h - 1 - y) + 0.5f;       // 위에서부터
                    float u = (fx / 16f + fy / 8f) * 0.5f;
                    float v = (fy / 8f - fx / 16f) * 0.5f;
                    if (u < 0 || v < 0 || u > cellsC || v > cellsR) continue;

                    float edge = Mathf.Min(Mathf.Min(u, cellsC - u), Mathf.Min(v, cellsR - v));
                    Color32 c;
                    if (edge < 0.12f) c = border;
                    else if (edge < 0.35f) c = outer;
                    else if (edge < 0.45f) c = border;
                    else
                    {
                        float du = Mathf.Abs(u - cellsC * 0.5f), dv = Mathf.Abs(v - cellsR * 0.5f);
                        float d = du + dv;
                        c = (d > 0.55f && d < 0.7f) || d < 0.18f ? motif : inner; // 가운데 마름모 무늬
                    }
                    px[y * w + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply();

            // 맨 위 꼭짓점 칸(0,0)의 가운데 = 꼭짓점에서 8px 아래
            s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(cellsR * 16f / w, (h - 8f) / h), PPU, 0, SpriteMeshType.FullRect);
            s.name = key;
            Cache[key] = s;
            return s;
        }

        // ───────── 색 바꾸기 (벽지·바닥) ─────────

        static int Rgb(Color32 c) => (c.r << 16) | (c.g << 8) | c.b;
        static Color32 Mul(Color32 c, float k) => new Color32((byte)Mathf.Clamp(c.r * k, 0, 255), (byte)Mathf.Clamp(c.g * k, 0, 255), (byte)Mathf.Clamp(c.b * k, 0, 255), 255);

        /// <summary>
        /// 벽 타일(make_room_tiles.ps1)의 원래 색 → 새 벽지 색. 밝은 면(오른쪽 뒷벽)은 크림 베이지 계열, 그늘진 면(왼쪽 뒷벽)은 모브 계열로 그려져 있습니다.
        /// 창문 틀·그림자도 같은 계열이라 벽지 색을 따라갑니다. 흰 몰딩과 유리는 그대로.
        /// </summary>
        public static Dictionary<int, Color32> WallMap(Color32 lit, Color32 shade)
        {
            return new Dictionary<int, Color32>
            {
                { 0xE7E1CF, lit }, { 0xD6D0BF, Mul(lit, 0.925f) }, { 0xC3BEAE, Mul(lit, 0.845f) }, { 0xE2DCC9, Mul(lit, 0.98f) },
                { 0xC0AAA6, shade }, { 0xAA908B, Mul(shade, 0.885f) }, { 0x98807C, Mul(shade, 0.8f) }, { 0x83706D, Mul(shade, 0.68f) },
                { 0x6E5252, Mul(shade, 0.57f) }, { 0xBBA4A0, Mul(shade, 0.975f) },
                { 0xEAE3DD, Color32.Lerp(shade, new Color32(255, 255, 255, 255), 0.65f) }, // 그늘진 면의 걸레받이
            };
        }

        /// <summary>바닥 타일의 크림 마루 3색 → 새 바닥 색.</summary>
        public static Dictionary<int, Color32> FloorMap(Color32 floor)
        {
            return new Dictionary<int, Color32>
            {
                { 0xFEFBEC, floor }, { 0xF6F1DF, Mul(floor, 0.97f) }, { 0xEFEBDA, Mul(floor, 0.945f) },
            };
        }

        /// <summary>그림의 정확히 같은 색 픽셀만 바꿔서 불러옵니다 (styleKey 로 캐시).</summary>
        public static Sprite LoadRecolored(string name, Vector2 pivotPx, string styleKey, Dictionary<int, Color32> map)
        {
            string key = $"{name}@{pivotPx.x},{pivotPx.y}#{styleKey}";
            if (Cache.TryGetValue(key, out var s) && s != null) return s;

            var src = Resources.Load<Texture2D>("Art/" + name);
            if (src == null || !src.isReadable) return Load(name, pivotPx);
            var px = src.GetPixels32();
            for (int i = 0; i < px.Length; i++)
                if (px[i].a > 0 && map.TryGetValue(Rgb(px[i]), out var to)) px[i] = new Color32(to.r, to.g, to.b, px[i].a);
            var tex = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height),
                new Vector2(pivotPx.x / tex.width, pivotPx.y / tex.height), PPU, 0, SpriteMeshType.FullRect);
            s.name = name + "_" + styleKey;
            Cache[key] = s;
            return s;
        }

        /// <summary>
        /// 바닥에 깔린 신문지 한 장 (cellsC × cellsR 칸 크기, 소수 가능). 피벗은 뒤쪽 꼭짓점 (칸 (c, r) 의 뒤 모서리에 놓으면 그 칸부터 덮음).
        /// </summary>
        public static Sprite Newspaper(float cellsC = 1.25f, float cellsR = 0.9f)
        {
            string key = $"newspaper{cellsC}x{cellsR}";
            if (Cache.TryGetValue(key, out var s) && s != null) return s;

            int w = Mathf.CeilToInt((cellsC + cellsR) * 16) + 2, h = Mathf.CeilToInt((cellsC + cellsR) * 8) + 2;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            var paper = new Color32(0xF2, 0xEE, 0xE2, 255);
            var paperShade = new Color32(0xE3, 0xDE, 0xD0, 255);
            var edge = new Color32(0xC3, 0xBE, 0xAE, 255);
            var ink = new Color32(0x6E, 0x6E, 0x6E, 255);
            var text = new Color32(0xA9, 0xA6, 0x9E, 255);
            var photo = new Color32(0xB9, 0xC6, 0xCF, 255);
            float topX = cellsR * 16f + 1f;   // 뒤쪽 꼭짓점 x

            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fx = x + 0.5f - topX, fy = (h - 1 - y) + 0.5f - 1f;
                    float u = (fx / 16f + fy / 8f) * 0.5f, v = (fy / 8f - fx / 16f) * 0.5f;
                    if (u < 0 || v < 0 || u > cellsC || v > cellsR) continue;
                    float pu = u * 16f, pv = v * 16f, W = cellsC * 16f, H = cellsR * 16f;
                    Color32 c = pu > W * 0.5f ? paper : paperShade;             // 가운데 접힌 자국: 왼쪽 장이 살짝 어두움
                    if (pu < 1f || pv < 1f || pu > W - 1f || pv > H - 1f) c = edge;
                    else if (pv > 2f && pv < 4f && pu > 2f && pu < W - 3f) c = ink;          // 큰 제목
                    else if (pu > 2.5f && pu < 8f && pv > 5.5f && pv < 11f) c = photo;      // 사진
                    else if (pv > 5.5f && pv < H - 2f && ((int)pv % 2 == 0) &&
                             ((pu > 9.5f && pu < W * 0.5f - 1f) || (pu > W * 0.5f + 1f && pu < W - 2.5f))) c = text; // 글 줄
                    px[y * w + x] = c;
                }
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(topX / w, (h - 1f) / h), PPU, 0, SpriteMeshType.FullRect);
            s.name = key;
            Cache[key] = s;
            return s;
        }

        // ───────── 작은 소품 (코드로 그림) ─────────

        /// <summary>문자 지도로 작은 도트 그림을 만듭니다. 위 줄부터, ' ' = 투명.</summary>
        static Sprite FromMap(string key, string[] rows, Dictionary<char, Color32> pal, Vector2 pivotPx)
        {
            if (Cache.TryGetValue(key, out var s) && s != null) return s;
            int h = rows.Length, w = rows[0].Length;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[w * h];
            for (int r = 0; r < h; r++)
                for (int x = 0; x < w; x++)
                    if (x < rows[r].Length && pal.TryGetValue(rows[r][x], out var c)) px[(h - 1 - r) * w + x] = c;
            tex.SetPixels32(px);
            tex.Apply();
            s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(pivotPx.x / w, pivotPx.y / h), PPU, 0, SpriteMeshType.FullRect);
            s.name = key;
            Cache[key] = s;
            return s;
        }

        /// <summary>물뿌리개 (오른쪽을 봄). 피벗 = 손잡이 아래. 물 나오는 끝 = <see cref="WateringCanSpoutPx"/>.</summary>
        public static Sprite WateringCan() => FromMap("watering_can", new[]
        {
            "     hhhh       ",
            "    h    h      ",
            "    h    h    oo",
            " oooooooooo  oLo",
            " oLBBBBBBBo oBo ",
            " oLBBBBBBBooBo  ",
            " oBBBBBBBBBBo   ",
            " oBBBBBBBBoo    ",
            " obbbbbbbbo     ",
            " oooooooooo     ",
        }, new Dictionary<char, Color32>
        {
            { 'o', new Color32(0x3A, 0x52, 0x67, 255) }, { 'h', new Color32(0x49, 0x65, 0x7D, 255) },
            { 'B', new Color32(0x82, 0xA9, 0xCA, 255) }, { 'b', new Color32(0x67, 0x8B, 0xAA, 255) },
            { 'L', new Color32(0xD7, 0xE3, 0xED, 255) },
        }, new Vector2(6, 3));

        /// <summary>물뿌리개 그림에서 물이 나오는 픽셀 (왼쪽 아래 기준).</summary>
        public static readonly Vector2 WateringCanSpoutPx = new Vector2(15.5f, 7.5f);

        public static Sprite WaterDrop() => FromMap("water_drop", new[] { "w", "W" }, new Dictionary<char, Color32>
        {
            { 'w', new Color32(0xD7, 0xE3, 0xED, 255) }, { 'W', new Color32(0x82, 0xA9, 0xCA, 255) },
        }, new Vector2(0.5f, 0.5f));

        /// <summary>바닥에 비치는 둥근 그림자 (들어 올렸을 때).</summary>
        public static Sprite Shadow() => FromMap("shadow", new[]
        {
            "   ssssss   ",
            " ssssssssss ",
            "ssssssssssss",
            " ssssssssss ",
            "   ssssss   ",
        }, new Dictionary<char, Color32> { { 's', new Color32(0x3A, 0x52, 0x67, 90) } }, new Vector2(6, 2.5f));

        static int LowestOpaqueRow(Texture2D tex)
        {
            if (!tex.isReadable) return 0;
            var px = tex.GetPixels32();
            for (int y = 0; y < tex.height; y++)
                for (int x = 0; x < tex.width; x++)
                    if (px[y * tex.width + x].a > 0) return y;
            return 0;
        }
    }
}
