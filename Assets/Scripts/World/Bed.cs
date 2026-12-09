using UnityEngine;

namespace PhotoIdle
{
    /// <summary>
    /// 주인공이 잘 수 있는 침대. 잘 때는 주인공 머리를 베개 위(headPos)에 놓고,
    /// 이불 부분만 잘라낸 그림(blanket)을 머리 위에 덮어서 이불 속에 누운 것처럼 보이게 합니다.
    /// 이불 그림은 몸이 들어간 만큼 볼록하게 솟아 있습니다 (MakeMound).
    /// </summary>
    public class Bed : MonoBehaviour
    {
        /// <summary>잘 때 주인공 턱이 놓일 위치 (월드).</summary>
        public Vector2 headPos;
        /// <summary>침대 그림의 정렬 순서. 머리는 +1, 이불은 +2.</summary>
        public int sortingOrder;
        /// <summary>이불 덮개 (평소에는 꺼져 있음).</summary>
        public SpriteRenderer blanket;
        /// <summary>침대에 들어가기 전에 서는 칸 (침대 옆).</summary>
        public Vector2Int sideCell;
        /// <summary>침대가 좌우로 뒤집혀(돌려) 있음: 잘 때 머리 그림도 뒤집습니다.</summary>
        public bool flip;
        /// <summary>뒷모습 침대 (머리판이 카메라 쪽): 머리 → 이불 위에 반투명 머리판을 덧그립니다 (거꾸로 누운 얼굴이 머리판 너머로 비쳐 보임).</summary>
        public bool back;
        /// <summary>뒷모습 침대의 머리판 덮개 (잘 때만 켜짐).</summary>
        public SpriteRenderer headboard;

        /// <summary>잘 때 머리 그림의 정렬 순서.</summary>
        public int HeadOrder => sortingOrder + 1;   // 침대 → 머리 → 이불(+2) → 핸드폰 팔(+3) → 뒷모습 머리판(+4)

        /// <summary>숨쉬는 이불: 몸통이 조금씩 더 솟은 그림들 (0 = 내쉼 … 끝 = 들이쉼). 없으면 null.</summary>
        public Sprite[] blanketFrames;
        /// <summary>누워서 핸드폰 볼 때의 이불: 이불 밖으로 꺼낸 팔 자리가 살짝 들린 그림들 (blanketFrames 와 같은 숨 순서). 없으면 null.</summary>
        public Sprite[] phoneFrames;
        bool _phone;
        Sprite[] Frames => _phone && phoneFrames != null ? phoneFrames : blanketFrames;

        /// <summary>잘 때 한 번 숨쉬는 데 걸리는 시간 (초).</summary>
        public const float BreathPeriod = 4f;
        /// <summary>들이쉴 때 몸통 이불이 더 솟는 높이 (픽셀): 그림마다 0 … 이 값.</summary>
        static readonly float[] BreathLift = { 0f, 0.7f, 1.4f, 2.1f };

        /// <summary>누움 / 일어남. phone: 누워서 핸드폰 (팔 자리가 들린 이불).</summary>
        public void SetOccupied(bool occupied, bool phone = false)
        {
            _phone = occupied && phone;
            if (blanket != null) blanket.enabled = occupied;
            if (headboard != null) headboard.enabled = occupied;
            if (Frames != null && blanket != null) blanket.sprite = Frames[0];
        }

        /// <summary>자는 동안 매 프레임: 숨에 맞춰 이불이 들썩입니다 (들이쉬고 내쉬는 끝에서 잠깐 머묾).</summary>
        public void Breathe(float time)
        {
            var frames = Frames;
            if (blanket == null || frames == null || frames.Length == 0) return;
            float k = 0.5f - 0.5f * Mathf.Cos(time / BreathPeriod * 2f * Mathf.PI);   // 0 → 1 → 0
            int i = Mathf.Clamp(Mathf.RoundToInt(k * (frames.Length - 1)), 0, frames.Length - 1);
            if (blanket.sprite != frames[i]) blanket.sprite = frames[i];
        }

        /// <summary>숨쉬는 이불 그림들 (MakeMound 를 들이쉰 정도마다). arm: 핸드폰 든 팔 자리가 들린 이불 (+1 침대 앞쪽 / -1 뒤쪽 / 0 없음).</summary>
        public static Sprite[] MakeMoundFrames(Sprite blanket, Vector2 chinPx, bool reverse = false, int arm = 0)
        {
            var frames = new Sprite[BreathLift.Length];
            for (int i = 0; i < frames.Length; i++) frames[i] = MakeMound(blanket, chinPx, reverse, BreathLift[i], arm);
            return frames;
        }

        // ───────── 이불 속 몸: 이불 픽셀을 몸 모양 높이만큼 위로 올립니다 ─────────

        // 침대 그림(bed.png)에서 몸이 눕는 방향: 베개(오른쪽 위) → 발판(왼쪽 아래). 그림 픽셀, 위에서 센 줄.
        static readonly Vector2 AlongDir = new Vector2(-0.894f, 0.447f);  // 머리 → 발
        static readonly Vector2 AcrossDir = new Vector2(0.912f, 0.41f);   // 침대 폭 방향
        const float BodyStart = 5f;    // 턱에서 어깨까지 (픽셀)
        // 몸을 침대 폭 방향으로 (+ = 침대 앞쪽, 뒷모습은 반대) 옮김 (픽셀). 누운 머리 그림은 턱이 바닥 높이에 놓여서
        // 볼록하게 솟은 몸이 그대로면 머리보다 침대 안쪽(화면 위)에 있어 보임 → 앞쪽으로 내려 얼굴 아래에서 이어지게.
        // 목 덩어리는 많이 옮기면 얼굴을 덮으니 조금만
        const float BodyShift = 4f;
        const float NeckShift = 1f;
        const float BodyLength = 23f;  // 어깨에서 발끝까지 (픽셀). 머리가 발 쪽으로 내려온 만큼 짧게 (발끝이 침대 발판을 넘지 않게)

        // 몸 부분별 볼록한 덩어리: 가운데 (길이 비율), 길이 반지름 (비율), 폭 반지름 (픽셀), 높이 (픽셀)
        static readonly Vector4[] Blobs =
        {
            new Vector4(-0.06f, 0.17f, 7.0f, 4.6f), // 목·어깨 (이불 끝이 턱 밑까지 볼록하게 올라와 목을 가림)
            new Vector4(0.34f, 0.30f, 8.5f, 7.2f),  // 몸통
            new Vector4(0.70f, 0.26f, 6.5f, 5.0f),  // 다리
            new Vector4(0.94f, 0.09f, 5.5f, 5.4f),  // 발끝 (이불이 뾰족)
        };

        // 핸드폰 든 팔: 얼굴이 향한 쪽으로 위팔을 뻗어 이불 속에 두고, 팔꿈치에서 아래팔만 이불 밖으로 꺼냄.
        // 이불 속 위팔(어깨 → 팔꿈치)이 이불을 살짝 들어 올리고, 팔꿈치 쪽이 가장 높음 (팔이 이불을 걸치고 나온 자리).
        // 팔 그림(bed_phone*.png)은 팔꿈치 꼭대기에서 나옴. 값: (길이 비율 t, 몸 가운데에서 팔 쪽으로 떨어진 픽셀)
        public static Vector2 ArmShoulder = new Vector2(0.06f, 5f), ArmElbow = new Vector2(0.17f, 13.5f);
        public static float ArmRadius = 3.2f, ArmHeight = 4.2f;

        /// <summary>이불 덮개 그림에서 몸이 누운 자리를 볼록하게 솟게 한 그림. chinPx: 턱 픽셀 (왼쪽 위 기준). reverse: 뒷모습 침대 (머리 → 발이 반대).
        /// breath: 숨을 들이쉬어 몸통이 더 솟는 높이 (픽셀).</summary>
        public static Sprite MakeMound(Sprite blanket, Vector2 chinPx, bool reverse = false, float breath = 0f, int arm = 0)
        {
            if (blanket == null || !blanket.texture.isReadable) return blanket;
            var r = blanket.textureRect;
            int w = (int)r.width, h = (int)r.height;
            var all = blanket.texture.GetPixels32();
            var src = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    src[y * w + x] = all[((int)r.y + y) * blanket.texture.width + (int)r.x + x];

            var outPx = Raise(src, w, h, chinPx, reverse, breath, arm);
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(outPx);
            tex.Apply();
            var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(blanket.pivot.x / w, blanket.pivot.y / h), blanket.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            s.name = blanket.name + "_mound";
            return s;
        }

        /// <summary>이불(파란 계열) 픽셀만: 발판(나무)은 그대로.</summary>
        static bool IsBlanket(Color32 c) => c.a > 0 && c.b > c.r + 8;

        static float Height(Vector2 p, Vector2 start, Vector2 along, float breath, int arm)
        {
            // 뒷모습 침대(along 이 반대)는 앞모습을 180도 돌린 것: 턱·몸·팔이 침대 폭 방향으로도 반대 → s 를 뒤집어 같은 식을 씀
            bool front = along.x < 0f;
            // p - start = t * BodyLength * along + s * AcrossDir 를 풉니다
            Vector2 a = along * BodyLength, b = AcrossDir, v = p - start;
            float det = a.x * b.y - a.y * b.x;
            float t = (v.x * b.y - v.y * b.x) / det;
            float s0 = (a.x * v.y - a.y * v.x) / det;
            if (!front) s0 = -s0;
            float best = 0f;
            for (int i = 0; i < Blobs.Length; i++)
            {
                var bl = Blobs[i];
                float s = s0 - (i == 0 ? NeckShift : BodyShift);
                float u = (t - bl.x) / bl.y, q = s / bl.z;
                float k = 1f - u * u - q * q;
                float top = bl.w + (i == 1 ? breath : 0f);   // 숨: 몸통만
                if (k > 0f) best = Mathf.Max(best, top * Mathf.Sqrt(k));
            }
            if (arm != 0)
            {
                // 위팔: 어깨 → 팔꿈치 선분까지의 거리 (픽셀). arm = +1 침대 앞쪽(+AcrossDir) / -1 뒤쪽
                float mid = BodyShift;
                Vector2 a0 = new Vector2(ArmShoulder.x * BodyLength, mid + arm * ArmShoulder.y);
                Vector2 a1 = new Vector2(ArmElbow.x * BodyLength, mid + arm * ArmElbow.y), pp = new Vector2(t * BodyLength, s0);
                Vector2 d = a1 - a0;
                float f = Mathf.Clamp01(Vector2.Dot(pp - a0, d) / d.sqrMagnitude);
                float q = Vector2.Distance(pp, a0 + d * f) / ArmRadius;
                float k = 1f - q * q;
                if (k > 0f) best = Mathf.Max(best, ArmHeight * (0.65f + 0.35f * f) * Mathf.Sqrt(k));
            }
            return best;
        }

        /// <summary>
        /// 높이 지도대로 이불 픽셀을 올려 그립니다. 먼 줄(위)부터 가까운 줄(아래) 순서로 그려서
        /// 가까운 볼록한 면이 먼 면을 가리고, 올라간 만큼의 앞면은 조금 어둡게 칠합니다.
        /// src / 결과는 Unity 순서 (아래 줄부터).
        /// </summary>
        public static Color32[] Raise(Color32[] src, int w, int h, Vector2 chinPx, bool reverse = false, float breath = 0f, int arm = 0)
        {
            var dst = (Color32[])src.Clone();
            Vector2 along = reverse ? -AlongDir : AlongDir;
            Vector2 start = chinPx + along * BodyStart;
            var hf = new float[w * h];   // 위에서 센 줄 기준, 부드러운 높이
            var tone = new int[w * h];   // -1 그늘, 0 보통, 1 밝음
            for (int yt = 0; yt < h; yt++)
                for (int x = 0; x < w; x++)
                {
                    var c = src[(h - 1 - yt) * w + x];
                    if (!IsBlanket(c)) continue;
                    var p = new Vector2(x + 0.5f, yt + 0.5f);
                    float hv = Height(p, start, along, breath, arm);
                    hf[yt * w + x] = hv;
                    if (hv <= 0f) continue;
                    // 빛은 왼쪽 위: 오른쪽으로 올라가는 면(왼쪽을 봄)·앞으로 올라가는 면(위를 봄)은 밝게
                    float gx = Height(p + Vector2.right, start, along, breath, arm) - Height(p - Vector2.right, start, along, breath, arm);
                    float gy = Height(p + Vector2.up, start, along, breath, arm) - Height(p - Vector2.up, start, along, breath, arm); // 위에서 센 줄: +y = 아래(앞)
                    float l = gx * 0.6f + gy * 0.2f + 0.1f;
                    tone[yt * w + x] = l > 0.35f ? 1 : l < -0.9f ? -1 : 0;
                }

            bool Wood(int x, int yt) { var c = src[(h - 1 - yt) * w + x]; return c.a > 0 && !IsBlanket(c); }
            var color = new Color32[w * h];   // 화면 자리마다 칠한 색
            var sh = new float[w * h];        // 화면 자리마다 덩어리 높이 (0 = 덩어리 아님)

            // 먼 줄부터 가까운 줄 순서로, 높이만큼 올려서 아래로 늘려 칠함 (가까운 면이 먼 면을 가림)
            for (int yt = 0; yt < h; yt++)
                for (int x = 0; x < w; x++)
                {
                    float hv = hf[yt * w + x];
                    int lift = Mathf.RoundToInt(hv);
                    if (lift <= 0) continue;
                    var c = src[(h - 1 - yt) * w + x];
                    int t = tone[yt * w + x];
                    var top = t > 0 ? Tint(c, 1.14f) : t < 0 ? Tint(c, 0.9f) : Tint(c, 1.04f);
                    for (int k = 0; k <= lift; k++)
                    {
                        int y = yt - lift + k;
                        if (y < 0 || Wood(x, y)) continue;
                        color[y * w + x] = top;
                        sh[y * w + x] = hv;
                    }
                }

            float S(int x, int y) => x < 0 || y < 0 || x >= w || y >= h ? 0f : sh[y * w + x];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float hv = sh[y * w + x];
                    if (hv <= 0f) continue;
                    var c = color[y * w + x];
                    if (S(x, y - 1) <= 0f && hv >= 1.5f) c = Tint(c, 0.66f);            // 윗선 테두리
                    else if (S(x, y + 1) <= 0f && hv >= 1.5f) c = Tint(c, 0.86f);       // 이불과 만나는 아래쪽 그늘
                    dst[(h - 1 - y) * w + x] = c;
                }
            return dst;
        }

        static Color32 Tint(Color32 c, float f) =>
            new Color32((byte)Mathf.Clamp(c.r * f, 0, 255), (byte)Mathf.Clamp(c.g * f, 0, 255), (byte)Mathf.Clamp(c.b * f, 0, 255), c.a);
    }
}
