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
        /// 여러 칸짜리 가구용: 가장 아래 불투명 줄의 가운데(= 바닥 마름모의 앞쪽 꼭짓점)를 피벗으로 삼습니다.
        /// pivotPx 는 왼쪽 아래 기준 픽셀 좌표.
        /// </summary>
        public static Sprite LoadBottom(string name, out Vector2 pivotPx)
        {
            pivotPx = Vector2.zero;
            var tex = Resources.Load<Texture2D>("Art/" + name);
            if (tex == null) return Load(name, Vector2.zero);
            int row = LowestOpaqueRow(tex);
            float sum = 0f; int n = 0;
            if (tex.isReadable)
            {
                var px = tex.GetPixels32();
                for (int x = 0; x < tex.width; x++)
                    if (px[row * tex.width + x].a > 0) { sum += x; n++; }
            }
            pivotPx = new Vector2(n > 0 ? sum / n + 0.5f : tex.width / 2f, row);
            return Load(name, pivotPx);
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
            // Classic: 붉은 페르시안 러그 / Modern: 민트색 러그 (Sprout Lands 팔레트의 청록 계열)
            var border = modern ? new Color32(0xD6, 0xF1, 0xCD, 255) : new Color32(214, 170, 92, 255);
            var outer = modern ? new Color32(0x7B, 0xA6, 0xB4, 255) : new Color32(122, 30, 26, 255);
            var inner = modern ? new Color32(0x9B, 0xD4, 0xC3, 255) : new Color32(158, 44, 34, 255);
            var motif = modern ? new Color32(0xB1, 0xE0, 0xBE, 255) : new Color32(226, 176, 98, 255);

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
