using System.Collections.Generic;
using UnityEngine;

namespace PhotoIdle
{
    /// <summary>
    /// 주인공의 8방향 서 있는 그림과 걷기 프레임.
    /// Resources/Art/Hero/{방향}.png, Resources/Art/Hero/walk_{방향}_{번호}.png 에서 읽습니다.
    /// 방향 이름: south, south-east, east, north-east, north, north-west, west, south-west
    /// </summary>
    public class HeroSpriteSet
    {
        public static readonly string[] Dirs =
            { "east", "north-east", "north", "north-west", "west", "south-west", "south", "south-east" };

        readonly Dictionary<string, Sprite> _idle = new Dictionary<string, Sprite>();
        readonly Dictionary<string, Sprite[]> _walk = new Dictionary<string, Sprite[]>();

        public float Height { get; private set; } // 그림 높이 (유닛)

        /// <summary>그림이 하나도 없으면 null (임시 도트를 씁니다).</summary>
        public static HeroSpriteSet Load(string folder = "Hero")
        {
            var south = Resources.Load<Texture2D>($"Art/{folder}/south");
            if (south == null) return null;

            // 모든 프레임이 같은 발 위치를 쓰도록 정면 그림의 가장 아래 불투명 줄을 기준으로 합니다
            var pivot = new Vector2(south.width / 2f, LowestOpaqueRow(south) + 1);
            var set = new HeroSpriteSet { Height = south.height / (float)Art.PPU };

            foreach (var d in Dirs)
            {
                var idle = Art.Load($"{folder}/{d}", pivot);
                if (idle != null) set._idle[d] = idle;

                var frames = new List<Sprite>();
                for (int i = 0; ; i++)
                {
                    if (Resources.Load<Texture2D>($"Art/{folder}/walk_{d}_{i}") == null) break;
                    frames.Add(Art.Load($"{folder}/walk_{d}_{i}", pivot));
                }
                if (frames.Count > 0) set._walk[d] = frames.ToArray();
            }
            return set;
        }

        public Sprite Idle(string dir) =>
            _idle.TryGetValue(dir, out var s) ? s : _idle.TryGetValue("south", out s) ? s : null;

        /// <summary>걷기 프레임. 그 방향 걷기가 없으면 서 있는 그림.</summary>
        public Sprite Walk(string dir, float time, float fps = 10f)
        {
            if (!_walk.TryGetValue(dir, out var frames)) return Idle(dir);
            return frames[(int)(time * fps) % frames.Length];
        }

        public bool HasWalk => _walk.Count > 0;

        /// <summary>
        /// 화면에서 움직이는 방향 → 8방향 이름. 아이소메트릭은 세로가 절반으로 눌려 있으니 세로를 2배로 펴서 계산합니다.
        /// (칸 c+1 로 가는 이동 = 오른쪽 아래 26.6° → south-east)
        /// </summary>
        public static string DirFromDelta(Vector2 delta)
        {
            float angle = Mathf.Atan2(delta.y * 2f, delta.x) * Mathf.Rad2Deg; // -180..180, 0 = east, 90 = north
            int sector = Mathf.RoundToInt(angle / 45f);
            sector = ((sector % 8) + 8) % 8;
            return Dirs[sector];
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
