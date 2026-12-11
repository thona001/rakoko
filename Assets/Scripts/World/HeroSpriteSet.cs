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
        readonly Dictionary<string, Sprite[]> _breath = new Dictionary<string, Sprite[]>();
        readonly Dictionary<string, Sprite[]> _breathClosed = new Dictionary<string, Sprite[]>(); // 눈 감은 숨쉬기
        readonly Dictionary<string, Sprite[]> _walkClosed = new Dictionary<string, Sprite[]>();   // 눈 감은 걷기
        readonly Dictionary<string, Sprite> _sit = new Dictionary<string, Sprite>();          // 의자에 앉은 그림 (ArtSource/make_sit.ps1)

        readonly Dictionary<string, Sprite> _sitClosed = new Dictionary<string, Sprite>();

        /// <summary>
        /// 주인공 그림의 1유닛당 픽셀 수. 64면 방(32)보다 2배 촘촘하게, 즉 절반 크기로 그려서
        /// 큰 원본 도트의 얼굴 디테일을 그대로 살립니다.
        /// </summary>
        public const int HeroPPU = 64;

        /// <summary>말하거나 반응할 때 바라보는 방향 (원본 그림의 방향).</summary>
        public const string FrontDir = "south-west";

        public float Height { get; private set; } // 그림 높이 (유닛)

        /// <summary>그림이 하나도 없으면 null (임시 도트를 씁니다).</summary>
        public static HeroSpriteSet Load(string folder = "Hero")
        {
            var front = Resources.Load<Texture2D>($"Art/{folder}/{FrontDir}");
            if (front == null) return null;

            var set = new HeroSpriteSet { Height = (front.height - LowestOpaqueRow(front)) / (float)HeroPPU };

            foreach (var d in Dirs)
            {
                // 방향마다 발 높이가 조금씩 달라서, 그 방향 그림의 가장 아래 불투명 줄을 발 위치로 삼습니다.
                // 걷기 프레임은 다리를 들어도 같은 발 위치를 써야 하니 서 있는 그림의 피벗을 그대로 씁니다.
                var tex = Resources.Load<Texture2D>($"Art/{folder}/{d}") ?? front;
                var pivot = new Vector2(tex.width / 2f, LowestOpaqueRow(tex) + 2);
                if (tex != front || d == FrontDir)
                    set._idle[d] = Art.Load($"{folder}/{d}", pivot, HeroPPU);

                var walk = LoadFrames(folder, $"walk_{d}", pivot, tex.height);
                if (walk.Length > 0) set._walk[d] = walk;
                var walkClosed = LoadFrames(folder, $"walk_blink_{d}", pivot, tex.height);
                if (walkClosed.Length == walk.Length && walkClosed.Length > 0) set._walkClosed[d] = walkClosed;
                // 의자에 앉은 그림: 서 있는 그림과 같은 피벗 (윗몸이 같은 자리, 몸을 내리는 건 게임 코드)
                if (Resources.Load<Texture2D>($"Art/{folder}/sit_{d}") != null)
                    set._sit[d] = Art.Load($"{folder}/sit_{d}", pivot, HeroPPU);
                if (Resources.Load<Texture2D>($"Art/{folder}/sit_blink_{d}") != null)
                    set._sitClosed[d] = Art.Load($"{folder}/sit_blink_{d}", pivot, HeroPPU);

                var breath = LoadFrames(folder, $"idle_{d}", pivot, tex.height);
                if (breath.Length > 0) set._breath[d] = breath;
                var closed = LoadFrames(folder, $"idle_blink_{d}", pivot, tex.height);
                if (closed.Length == breath.Length && closed.Length > 0) set._breathClosed[d] = closed;
            }
            set.MakeSleepFrames();
            return set;
        }

        // ─── 침대에서 잘 때: 누운 머리 그림 (없으면 눈 감은 숨쉬기 프레임의 머리 부분만 잘라 씀). 몸은 이불 아래 ───
        // 원본(80x100, south-west)에서 위 59줄 (턱 바로 아래까지), 턱 = (39, 위에서 55줄)
        const int SleepCropRows = 59;
        const float SleepChinX = 39f, SleepChinRowFromTop = 55f;
        // 뒷모습 침대 (머리가 카메라 쪽): 뒤통수 (north-east) 위 55줄, 목 = (41, 위에서 53줄)
        const int SleepBackCropRows = 55;
        const float SleepBackChinX = 41f, SleepBackChinRowFromTop = 53f;
        Sprite[] _sleep, _sleepBack;
        Sprite _sleepFlip, _sleepBackFlip; // 돌려 놓은 침대용 (좌우로 뒤집지 않고 따로 그림: 사이드 포니테일이 늘 캐릭터 왼쪽). 뒷모습은 없음(null) → 좌우로 뒤집어 씀

        // 누운 머리 (ArtSource/make_sleep.ps1): 정수리가 침대 머리판 쪽으로 눕혀 돌린 그림. 피벗 = 턱 (왼쪽 아래 기준 픽셀)
        //  sleep.png (90x101): 턱 = 위에서 (20, 63) → 아래에서 (20, 38)
        //  sleep_back.png (90x101, 앞모습 얼굴을 거꾸로): 턱 = 위에서 (69, 37) → 아래에서 (69, 64)
        static readonly Vector2 SleepPivot = new Vector2(20f, 38f);
        static readonly Vector2 SleepBackPivot = new Vector2(69f, 64f);
        //  sleep_flip.png (90x101): 턱 = 위에서 (69, 63) → 아래에서 (69, 38)
        static readonly Vector2 SleepFlipPivot = new Vector2(69f, 38f);

        // 누워서 핸드폰 (ArtSource/make_sleep.ps1 → sleep_phone*.png: 눈 뜬 얼굴, 턱 = 자는 그림과 같음,
        //  ArtSource/make_phone.ps1 → bed_phone*.png: 이불 밖으로 꺼낸 팔 + 핸드폰, 피벗 = 턱 / 목)
        Sprite _phoneHead, _phoneHeadFlip, _phoneHeadBack, _bedPhone, _bedPhoneFlip, _bedPhoneBack, _bedPhoneBackFlip;
        static readonly Vector2 BedPhonePivot = new Vector2(8f, 20f), BedPhoneFlipPivot = new Vector2(40f, 20f);
        static readonly Vector2 BedPhoneBackPivot = new Vector2(20f, 12f);

        /// <summary>침대에서 핸드폰 볼 때 머리 (눈 뜬 얼굴. 뒷모습 침대는 거꾸로 누운 얼굴).</summary>
        public Sprite PhoneHead(bool back, bool flip)
        {
            var s = back ? _phoneHeadBack : (flip ? _phoneHeadFlip : _phoneHead);   // 뒷모습 돌린 침대는 좌우로 뒤집어 씀 (SleepNeedsMirror)
            return s != null ? s : Sleeping(0f, back, flip);
        }

        /// <summary>침대에서 이불 밖으로 꺼내 핸드폰을 든 팔 (피벗 = 누운 머리의 턱). 없으면 null.</summary>
        public Sprite BedPhoneArm(bool back, bool flip) => back ? (flip ? _bedPhoneBackFlip : _bedPhoneBack) : (flip ? _bedPhoneFlip : _bedPhone);

        /// <summary>손에 든 핸드폰 (피벗 = 가운데).</summary>
        public Sprite HandPhone { get; private set; }
        /// <summary>손에 든 마운자로 펜 (화요일 주사).</summary>
        public Sprite HandPen { get; private set; }

        void MakeSleepFrames()
        {
            _phoneHead = Art.Load("Hero/sleep_phone", new Vector2(32f, 30f), HeroPPU);   // 턱 = 몸 pivot
            _phoneHeadFlip = Art.Load("Hero/sleep_phone_flip", new Vector2(68f, 30f), HeroPPU);
            _phoneHeadBack = Art.Load("Hero/sleep_phone_back", SleepBackPivot, HeroPPU);   // 자는 얼굴과 같은 각도·크기
            _bedPhone = Art.Load("Hero/bed_phone", BedPhonePivot, HeroPPU);
            _bedPhoneFlip = Art.Load("Hero/bed_phone_flip", BedPhoneFlipPivot, HeroPPU);
            _bedPhoneBack = Art.Load("Hero/bed_phone_back", BedPhoneBackPivot, HeroPPU);
            _bedPhoneBackFlip = Art.Load("Hero/bed_phone_back_flip", BedPhoneBackPivot, HeroPPU);
            HandPhone = Art.Load("Hero/phone", new Vector2(3.5f, 5f), HeroPPU);
            HandPen = Art.Load("Hero/mounjaro", new Vector2(4f, 8.5f), HeroPPU);   // 8x14, 그림 속 주먹 가운데(아래에서 5.5)가 두 손 자리(잡는 점보다 3 아래)에 오게

            // 누운 머리 그림이 있으면 그것을, 없으면 서 있는 머리를 잘라 씁니다
            var lying = Art.Load("Hero/sleep", SleepPivot, HeroPPU);
            if (lying != null) _sleep = new[] { lying };
            else if (_breathClosed.TryGetValue(FrontDir, out var src) || _breath.TryGetValue(FrontDir, out src))
                _sleep = CropHeads(src, SleepCropRows, SleepChinX, SleepChinRowFromTop, "sleep_");

            var lyingBack = Art.Load("Hero/sleep_back", SleepBackPivot, HeroPPU);
            if (lyingBack != null) _sleepBack = new[] { lyingBack };
            else if (_breath.TryGetValue("north-east", out var back))
                _sleepBack = CropHeads(back, SleepBackCropRows, SleepBackChinX, SleepBackChinRowFromTop, "sleep_back_");

            _sleepFlip = Art.Load("Hero/sleep_flip", SleepFlipPivot, HeroPPU);
            // 뒷모습 돌린 침대: 따로 그리면 포니테일이 낮은 머리판 옆 틈으로 늘어져서 sleep_back 을 좌우로 뒤집어 씀 (_sleepBackFlip = null)
        }

        static Sprite[] CropHeads(Sprite[] src, int cropRows, float chinX, float chinRowFromTop, string name)
        {
            var heads = new Sprite[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                var tex = src[i].texture;
                int rows = Mathf.Min(cropRows, tex.height);
                var rect = new Rect(0, tex.height - rows, tex.width, rows);
                var pivot = new Vector2(chinX / tex.width, (rows - chinRowFromTop - 0.5f) / rows);
                heads[i] = Sprite.Create(tex, rect, pivot, HeroPPU, 0, SpriteMeshType.FullRect);
                heads[i].name = name + i;
            }
            return heads;
        }

        /// <summary>침대에 누운 머리 (피벗 = 턱). back: 뒷모습 침대용 뒤통수. flip: 돌려 놓은 침대. 없으면 null.</summary>
        /// <remarks>flip 인데 따로 그린 그림이 없으면 보통 그림을 주니, 그때는 <see cref="SleepNeedsMirror"/> 로 좌우를 뒤집어야 합니다.</remarks>
        public Sprite Sleeping(float time, bool back = false, bool flip = false, float fps = 2f)
        {
            if (flip && !SleepNeedsMirror(back)) return back ? _sleepBackFlip : _sleepFlip;
            var frames = back && _sleepBack != null ? _sleepBack : _sleep;
            return frames == null || frames.Length == 0 ? null : frames[(int)(time * fps) % frames.Length];
        }

        /// <summary>돌려 놓은 침대에서 누운 머리를 좌우로 뒤집어야 하는지 (따로 그린 그림이 없을 때).</summary>
        public bool SleepNeedsMirror(bool back) => (back ? _sleepBackFlip : _sleepFlip) == null;

        /// <summary>{folder}/{prefix}_0, _1, ... 를 없는 번호가 나올 때까지 읽습니다.</summary>
        static Sprite[] LoadFrames(string folder, string prefix, Vector2 pivot, int baseHeight)
        {
            var frames = new List<Sprite>();
            for (int i = 0; ; i++)
            {
                var tex = Resources.Load<Texture2D>($"Art/{folder}/{prefix}_{i}");
                if (tex == null) break;
                // 걷기 그림은 내디딘 발이 서 있는 그림보다 내려가서 캔버스가 아래로 더 김 (위는 같은 자리): 늘어난 줄만큼 피벗을 올림
                frames.Add(Art.Load($"{folder}/{prefix}_{i}", pivot + new Vector2(0f, tex.height - baseHeight), HeroPPU));
            }
            return frames.ToArray();
        }

        /// <summary>의자에 앉은 그림 (다리를 앞으로 뻗음, 4방향). 없으면 null.</summary>
        public Sprite Sitting(string dir, bool eyesClosed = false)
        {
            if (eyesClosed && _sitClosed.TryGetValue(dir, out var closed)) return closed;
            return _sit.TryGetValue(dir, out var s) ? s : null;
        }

        public Sprite Idle(string dir) =>
            _idle.TryGetValue(dir, out var s) ? s : _idle.TryGetValue(FrontDir, out s) ? s : null;

        /// <summary>서 있을 때 숨쉬는 프레임. 그 방향 숨쉬기가 없으면 서 있는 그림.</summary>
        /// <param name="eyesClosed">true 면 눈 감은 그림 (그 방향에 없으면 뜬 그림: 뒷모습은 눈이 안 보여서 없음)</param>
        public Sprite Breathing(string dir, float time, bool eyesClosed = false, float fps = 4f)
        {
            if (!_breath.TryGetValue(dir, out var frames)) return Idle(dir);
            if (eyesClosed && _breathClosed.TryGetValue(dir, out var closed)) frames = closed;
            return frames[(int)(time * fps) % frames.Length];
        }

        /// <summary>걷기 프레임. 그 방향 걷기가 없으면 서 있는 그림.</summary>
        public Sprite Walk(string dir, float time, bool eyesClosed = false, float fps = 14f)
        {
            if (!_walk.TryGetValue(dir, out var frames)) return Idle(dir);
            if (eyesClosed && _walkClosed.TryGetValue(dir, out var closed)) frames = closed;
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
