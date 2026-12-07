using System.Collections.Generic;
using UnityEngine;

namespace PhotoIdle
{
    /// <summary>
    /// 실제 도트 그림이 들어오기 전까지 쓰는 임시 스프라이트를 코드로 생성합니다.
    /// 나중에 진짜 스프라이트로 교체하면 이 파일은 지워도 됩니다.
    /// </summary>
    public static class PixelSprites
    {
        public const int PPU = 16;

        static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        // 도메인 리로드 없이 플레이 모드에 다시 들어오면 static 캐시에 이전 판의 (이미 파괴된) 스프라이트가 남습니다
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache() => Cache.Clear();

        public static Sprite FromPattern(string key, string[] rows, Dictionary<char, Color32> palette, Vector2 pivot)
        {
            if (Cache.TryGetValue(key, out var cached)) return cached;

            int h = rows.Length, w = rows[0].Length;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = key
            };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                string row = rows[h - 1 - y]; // 텍스처는 아래쪽부터
                for (int x = 0; x < w; x++)
                {
                    char c = x < row.Length ? row[x] : '.';
                    px[y * w + x] = palette.TryGetValue(c, out var col) ? col : new Color32(0, 0, 0, 0);
                }
            }
            tex.SetPixels32(px);
            tex.Apply();

            var sprite = Sprite.Create(tex, new Rect(0, 0, w, h), pivot, PPU);
            sprite.name = key;
            Cache[key] = sprite;
            return sprite;
        }

        /// <summary>단색 사각형 (1픽셀). 스케일로 크기를 정합니다.</summary>
        public static Sprite Solid
        {
            get
            {
                if (Cache.TryGetValue("solid", out var s)) return s;
                var tex = new Texture2D(1, 1) { filterMode = FilterMode.Point };
                tex.SetPixel(0, 0, Color.white);
                tex.Apply();
                s = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1);
                Cache["solid"] = s;
                return s;
            }
        }

        // ─── 주인공 임시 도트 (12×16) ───
        static readonly string[] HeroRows =
        {
            "...HHHHHH...",
            "..HHHHHHHH..",
            ".HHSSSSSSHH.",
            ".HSSESSESSH.",
            ".HSSSSSSSSH.",
            ".HHSSPPSSHH.",
            "..H.SSSS.H..",
            "...CCCCCC...",
            "..CCCWWCCC..",
            ".SCCCWWCCCS.",
            ".SCCCCCCCCS.",
            "...CCCCCC...",
            "...KKKKKK...",
            "...LL..LL...",
            "...LL..LL...",
            "...BB..BB...",
        };

        public static Sprite Hero => FromPattern("hero", HeroRows, new Dictionary<char, Color32>
        {
            { 'H', new Color32(92, 64, 140, 255) },   // 머리
            { 'S', new Color32(255, 220, 190, 255) }, // 피부
            { 'E', new Color32(40, 30, 60, 255) },    // 눈
            { 'P', new Color32(240, 140, 150, 255) }, // 볼
            { 'C', new Color32(235, 235, 245, 255) }, // 옷
            { 'W', new Color32(230, 120, 140, 255) }, // 리본
            { 'K', new Color32(70, 70, 110, 255) },   // 치마
            { 'L', new Color32(255, 220, 190, 255) }, // 다리
            { 'B', new Color32(60, 40, 40, 255) },    // 신발
        }, new Vector2(0.5f, 0f));
    }
}
