namespace PhotoIdle
{
    /// <summary>
    /// 주인공 그림에 팔 자세를 다시 그립니다: 늘어뜨린 아래팔을 지우고, 팔꿈치에서 손까지 새 아래팔을 그립니다.
    ///  - 뒷모습(북동·북서): 앞쪽(키보드·화분 쪽)으로 뻗은 아래팔 하나 (다른 팔은 몸에 가려짐)
    ///  - 앞모습(남동·남서, 타자만): 책상이 주인공 앞(카메라 쪽)에 있으니 두 아래팔을 책상 위에 올린 그림을
    ///    따로 돌려줘서(<c>over</c>) 책상보다 앞에 그리게 합니다.
    /// 픽셀은 ARGB int 배열, 위에서부터 센 줄 (Unity 와 따로 테스트할 수 있게 UnityEngine 을 쓰지 않음).
    /// </summary>
    public static class HeroArms
    {
        public const int W = 80, H = 100;

        /// <summary>한 방향 그림의 팔 정보 (위에서부터 센 픽셀 좌표).</summary>
        public struct Rig
        {
            public int fx0, fx1, fCut, fBottom;   // 다시 그릴 (가까운) 팔: 지울 영역 x 범위와 지우기 시작 줄, 끝 줄
            public int ox0, ox1, oCut, oBottom;   // 다른 팔 (타자 칠 때는 이 팔도 앞으로 뻗음)
            public float elbowX, elbowY;          // 가까운 팔의 팔꿈치
            public int dirX;                      // 앞쪽이 화면 오른쪽(+1) / 왼쪽(-1)
            public float keyX, keyY;              // 타자: 가까운 손이 키보드에 놓이는 곳
            public bool front;                    // 앞모습: 두 아래팔을 책상 위(over)에 그림
            public float oElbowX, oElbowY;        // 앞모습: 다른 팔의 팔꿈치 (책상 가장자리 위)
            public float oKeyX, oKeyY;            // 앞모습: 다른 손이 키보드에 놓이는 곳
            public float edgeX, edgeY, edgeSlope; // 앞모습: 책상 윗면 뒤쪽 모서리 (x 에서의 줄 = edgeY + (x - edgeX) * edgeSlope).
                                                  // 다른 팔은 이 줄 아래(책상 위)만 그려서 책상 뒤에서 나온 것처럼
            public int chestX0, chestX1, chestY0, chestY1;   // 앞모습: 가슴 옷 상자 (make_walk 의 가슴 상자와 같은 자리). 먼 팔은 이 옷 뒤로 지나감
            public float oTuckX, oTuckY;          // 앞모습 들기: 가슴 뒤에 숨은 먼 팔의 팔꿈치 (원래 손이 늘어져 있던 자리, 몸 밖으로 안 튀어나오게)
            public float phoneX, phoneY;          // 앞모습 한 손 핸드폰: 가까운 손 자리 (핸드폰은 그 3px 위)
        }

        public static readonly Rig NorthEast = new Rig
        {
            fx0 = 46, fx1 = 59, fCut = 66, fBottom = 82,
            ox0 = 31, ox1 = 38, oCut = 66, oBottom = 76,
            elbowX = 52, elbowY = 65, dirX = 1,
            keyX = 58.5f, keyY = 59.5f,
        };

        public static readonly Rig NorthWest = new Rig
        {
            fx0 = 21, fx1 = 31, fCut = 65, fBottom = 76,
            ox0 = 45, ox1 = 56, oCut = 64, oBottom = 74,
            elbowX = 27, elbowY = 64, dirX = -1,
            keyX = 21.5f, keyY = 58.5f,
        };

        /// <summary>남동: 가까운 팔은 화면 왼쪽, 책상은 오른쪽 아래. 손은 허리 앞 책상 위에서 모입니다.</summary>
        public static readonly Rig SouthEast = new Rig
        {
            fx0 = 26, fx1 = 40, fCut = 70, fBottom = 81,
            ox0 = 51, ox1 = 60, oCut = 66, oBottom = 79,
            elbowX = 36.5f, elbowY = 69.5f, dirX = 1,
            keyX = 45.5f, keyY = 72.5f,
            front = true,
            oElbowX = 55.5f, oElbowY = 59.5f, oKeyX = 51.5f, oKeyY = 69.5f,
            edgeX = 45f, edgeY = 65f, edgeSlope = -0.5f,
            chestX0 = 40, chestX1 = 57, chestY0 = 63, chestY1 = 71,
            oTuckX = 58f, oTuckY = 68.5f,
            phoneX = 42.5f, phoneY = 65.5f,
        };

        /// <summary>남서: 남동을 좌우로 뒤집은 자리.</summary>
        public static readonly Rig SouthWest = Mirror(SouthEast);

        static Rig Mirror(Rig r)
        {
            return new Rig
            {
                fx0 = W - 1 - r.fx1, fx1 = W - 1 - r.fx0, fCut = r.fCut, fBottom = r.fBottom,
                ox0 = W - 1 - r.ox1, ox1 = W - 1 - r.ox0, oCut = r.oCut, oBottom = r.oBottom,
                elbowX = W - r.elbowX, elbowY = r.elbowY, dirX = -r.dirX,
                keyX = W - r.keyX, keyY = r.keyY,
                front = r.front,
                oElbowX = W - r.oElbowX, oElbowY = r.oElbowY, oKeyX = W - r.oKeyX, oKeyY = r.oKeyY,
                edgeX = W - r.edgeX, edgeY = r.edgeY, edgeSlope = -r.edgeSlope,
                chestX0 = W - 1 - r.chestX1, chestX1 = W - 1 - r.chestX0, chestY0 = r.chestY0, chestY1 = r.chestY1,
                oTuckX = W - r.oTuckX, oTuckY = r.oTuckY,
                phoneX = W - r.phoneX, phoneY = r.phoneY,
            };
        }

        public enum Pose { Type, Water }

        /// <summary>
        /// 물 주기 등: 가까운 팔 하나를 팔꿈치에서 (handDX, handDY) 만큼 뻗은 그림 (앞쪽 = +X, 위 = -Y).
        /// pose == Type 이면 다른 팔도 지웁니다 (몸에 가려짐).
        /// </summary>
        public static int[] Draw(int[] src, Rig rig, Pose pose, int handDX, int handDY)
        {
            var px = (int[])src.Clone();
            int skin, outline, shade;
            Colors(src, rig, out skin, out outline, out shade);
            Cut(px, rig.fx0, rig.fx1, rig.fCut, rig.fBottom, outline);
            if (pose == Pose.Type) Cut(px, rig.ox0, rig.ox1, rig.oCut, rig.oBottom, outline);
            float hx, hy;
            Hand(rig, handDX, handDY, out hx, out hy);
            if (rig.front) Forearm(px, rig.elbowX, rig.elbowY, hx - 0.5f, hy - 0.5f, skin, outline, shade);
            else ForearmBehind(px, rig.elbowX, rig.elbowY, hx - 0.5f, hy - 0.5f, skin, outline, shade);
            return px;
        }

        /// <summary>
        /// 타자 치는 그림. variant: 0·1 = 두 손을 키보드에 올림, 2·3 = 손을 번갈아 살짝 들었다 누름.
        /// 팔 전체를 휘두르지 않고 손끝만 1~2 픽셀 움직여서 자연스럽게.
        /// 앞모습이면 over 에 새로 그린 팔만 담아 돌려줍니다 (책상 앞에 겹쳐 그릴 것). 뒷모습은 null.
        /// </summary>
        public static int[] Type(int[] src, Rig rig, int variant, out int[] over)
        {
            var px = (int[])src.Clone();
            int skin, outline, shade;
            Colors(src, rig, out skin, out outline, out shade);
            Cut(px, rig.fx0, rig.fx1, rig.fCut, rig.fBottom, outline);
            Cut(px, rig.ox0, rig.ox1, rig.oCut, rig.oBottom, outline);
            over = null;
            float hx = rig.keyX, hy = rig.keyY;
            if (!rig.front)
            {
                // 보이는 손 하나: 2 = 살짝 듦, 3 = 옆 키를 누름
                if (variant == 2) hy -= 1.5f;
                if (variant == 3) { hx += 0.8f * rig.dirX; hy += 0.4f; }
                ForearmBehind(px, rig.elbowX, rig.elbowY, hx, hy, skin, outline, shade);
                return px;
            }

            // 앞모습: 두 손이 번갈아 (2 = 가까운 손 듦, 3 = 다른 손 듦)
            float ohx = rig.oKeyX, ohy = rig.oKeyY;
            if (variant == 2) { hy -= 1.5f; ohy += 0.3f; }
            if (variant == 3) { ohy -= 1.5f; hy += 0.3f; }
            over = new int[W * H];
            // 다른 팔: 몸이 책상에 가려진 쪽이라 책상 위(over)에만, 뒤쪽 모서리 아래로만
            var far = (int[])px.Clone();
            Forearm(far, rig.oElbowX, rig.oElbowY, ohx, ohy, skin, outline, shade);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (far[i] != px[i] && y + 0.5f >= rig.edgeY + (x + 0.5f - rig.edgeX) * rig.edgeSlope) over[i] = far[i];
                }
            // 가까운 팔: 몸 그림에도 그리고 (책상 밖으로 보이는 곳), 책상 위로도
            var before = (int[])px.Clone();
            Forearm(px, rig.elbowX, rig.elbowY, hx, hy, skin, outline, shade);
            for (int i = 0; i < px.Length; i++) if (px[i] != before[i]) over[i] = px[i];
            return px;
        }

        /// <summary>
        /// 핸드폰 보기: 두 아래팔을 가슴 앞으로 모아 핸드폰을 듭니다 (앞모습). 뒷모습은 앞으로 뻗은 팔 하나 (핸드폰은 몸에 가려 안 보임).
        /// 앞모습의 먼 팔은 가슴 옷 뒤로 지나가서 아래팔 끝(팔꿈치)만 가슴 옆으로 보입니다 (원래 그림도 그 팔은 가슴에 가려 있음).
        /// squeeze: 두 팔이 가슴 앞으로 모이면 가슴이 눌려 1px 올라감 (주사 펜을 들 때).
        /// (phoneX, phoneY) = 핸드폰 가운데 (위에서 센 픽셀). 앞모습이 아니면 false.
        /// </summary>
        public static int[] Hold(int[] src, Rig rig, int lift, out float phoneX, out float phoneY, out bool visible, bool squeeze = false)
        {
            var px = (int[])src.Clone();
            int skin, outline, shade;
            Colors(src, rig, out skin, out outline, out shade);
            Cut(px, rig.fx0, rig.fx1, rig.fCut, rig.fBottom, outline);
            Cut(px, rig.ox0, rig.ox1, rig.oCut, rig.oBottom, outline);
            if (!rig.front)
            {
                Forearm(px, rig.elbowX, rig.elbowY, rig.keyX, rig.keyY - 2f, skin, outline, shade);
                phoneX = rig.keyX; phoneY = rig.keyY - 4f; visible = false;
                return px;
            }
            // 두 손이 가슴 앞 가운데에서 만남 (타자 칠 때 두 손 자리의 가운데, 조금 위)
            float s = rig.oKeyX >= rig.keyX ? 1f : -1f;
            float cx = (rig.keyX + rig.oKeyX) * 0.5f, cy = (rig.keyY < rig.oKeyY ? rig.keyY : rig.oKeyY) - 2f;
            cy -= lift;
            if (squeeze) LiftChest(px, rig);
            // 먼 팔: 가슴 옷이 있는 곳은 건너뛰고 그려서 가슴 뒤에서 나온 것처럼
            var far = (int[])px.Clone();
            Forearm(far, rig.oTuckX, rig.oTuckY, cx + 2.5f * s, cy, skin, outline, shade);
            for (int i = 0; i < px.Length; i++) if (far[i] != px[i] && !Chest(px, rig, i % W, i / W)) px[i] = far[i];
            Forearm(px, rig.elbowX, rig.elbowY, cx - 2.5f * s, cy + 1f, skin, outline, shade);
            phoneX = cx; phoneY = cy - 3f; visible = true;
            return px;
        }

        /// <summary>
        /// 서서 핸드폰 보기 (한 손): 화면 쪽 가까운 팔만 팔꿈치에서 가슴 앞으로 올려 핸드폰을 받치고, 다른 팔은 늘어뜨린 그대로 (앞모습).
        /// 뒷모습은 Hold 와 같음 (핸드폰은 몸에 가려 안 보임). (phoneX, phoneY) = 핸드폰 가운데 (위에서 센 픽셀).
        /// </summary>
        public static int[] HoldPhone(int[] src, Rig rig, out float phoneX, out float phoneY, out bool visible)
        {
            if (!rig.front) return Hold(src, rig, 0, out phoneX, out phoneY, out visible);
            var px = (int[])src.Clone();
            if (rig.dirX < 0) { TiltHead(px); src = px; px = (int[])src.Clone(); }   // 남서 (서서 핸드폰은 늘 이 방향): 고개를 보는 쪽으로 살짝 숙임
            int skin, outline, shade;
            Colors(src, rig, out skin, out outline, out shade);
            Cut(px, rig.fx0, rig.fx1, rig.fCut, rig.fBottom, outline);
            Forearm(px, rig.elbowX, rig.elbowY, rig.phoneX, rig.phoneY, skin, outline, shade);
            phoneX = rig.phoneX; phoneY = rig.phoneY - 3f; visible = true;
            return px;
        }

        /// <summary>
        /// 먹기: 두 손으로 음식 양옆을 잡고, 두 아래팔이 모두 가슴 앞을 가로지릅니다 (앞모습). 가슴은 팔에 눌려 2px 올라감.
        /// 한입 들 때(lift) 팔꿈치도 절반만큼 같이 듭니다. 뒷모습은 Hold 와 같음. (foodX, foodY) = 음식 놓을 손 자리 (위에서 센 픽셀).
        /// </summary>
        public static int[] HoldFood(int[] src, Rig rig, int lift, out float foodX, out float foodY, out bool visible)
        {
            if (!rig.front) return Hold(src, rig, lift, out foodX, out foodY, out visible);
            var px = (int[])src.Clone();
            int skin, outline, shade;
            Colors(src, rig, out skin, out outline, out shade);
            Cut(px, rig.fx0, rig.fx1, rig.fCut, rig.fBottom, outline);
            Cut(px, rig.ox0, rig.ox1, rig.oCut, rig.oBottom, outline);
            LiftChest(px, rig);
            LiftChest(px, rig);
            float s = rig.oKeyX >= rig.keyX ? 1f : -1f, gap = 4.5f, rise = lift * 0.5f + 1f;
            float cx = (rig.keyX + rig.oKeyX) * 0.5f, cy = (rig.keyY < rig.oKeyY ? rig.keyY : rig.oKeyY) - 4f - lift;
            Forearm(px, rig.oTuckX, rig.oTuckY - rise, cx + gap * s, cy, skin, outline, shade);
            Forearm(px, rig.elbowX, rig.elbowY - rise, cx - gap * s, cy + 1f, skin, outline, shade);
            foodX = cx; foodY = cy; visible = true;
            return px;
        }

        // 고개 숙이기 (남서 앞모습): 줄 묶음별로 보는 쪽(왼쪽)으로 옮길 픽셀 수. (0번 숨쉬기 그림에서 이 줄까지, 이만큼).
        // 눈·입·볼이 있는 줄(37~55)은 한 묶음이라 얼굴 모양은 그대로, 옮기는 양이 바뀌는 곳은 머리카락 줄과 턱 밑 줄.
        static readonly int[] TiltBands = { 9, 5, 19, 4, 29, 3, 36, 2, 55, 1 };
        const int TiltNeck = 57, TiltTop = 3;   // 목 줄 (이 줄까지가 머리), 0번 숨쉬기 그림의 정수리 줄 (숨쉬면 머리가 1px 오르내려서 이걸로 맞춤)

        /// <summary>
        /// 핸드폰을 내려다보는 고개 (남서): 목 줄 위 가로줄을 통째로 왼쪽으로 옮김 (위로 갈수록 많이 → 약 5도 기울어짐).
        /// 픽셀을 다시 그리지 않아서 색·모양이 그대로이고 없어지거나 생기는 픽셀이 없음.
        /// 목 아래로 늘어진 뒤쪽(오른쪽) 머리카락·리본 끈도 1px 같이 옮겨 이음매가 끊기지 않게: 몸과 사이의 빈 칸으로 밀어 넣어 몸 픽셀은 그대로.
        /// </summary>
        static void TiltHead(int[] px)
        {
            int top = -1;
            for (int y = 0; y < H && top < 0; y++) for (int x = 0; x < W; x++) if (A(px[y * W + x]) != 0) { top = y; break; }
            if (top < 0) return;
            int dy = top - TiltTop, seam = TiltNeck + dy;
            var src = (int[])px.Clone();
            for (int y = 0; y <= seam && y < H; y++)
            {
                int sh = 0;
                for (int b = 0; b + 1 < TiltBands.Length; b += 2) if (y - dy <= TiltBands[b]) { sh = TiltBands[b + 1]; break; }
                if (sh == 0) continue;
                for (int x = 0; x < W; x++) px[y * W + x] = x + sh < W ? src[y * W + x + sh] : 0;
            }
            for (int y = seam + 1; y < H; y++)
            {
                int g = -1;
                for (int x = 50; x < W; x++) if (A(px[y * W + x]) == 0) { g = x; break; }
                if (g < 0) continue;
                bool any = false;
                for (int x = g + 1; x < W; x++) if (A(px[y * W + x]) != 0) { any = true; break; }
                if (!any) continue;
                for (int x = g; x < W - 1; x++) px[y * W + x] = px[y * W + x + 1];
                px[y * W + W - 1] = 0;
            }
        }

        /// <summary>가슴 상자 안의 옷 픽셀 (살색·팔 테두리 빼고: 빨강이 파랑보다 뚜렷이 큰 색이 살).</summary>
        static bool Chest(int[] px, Rig rig, int x, int y)
        {
            if (x < rig.chestX0 || x > rig.chestX1 || y < rig.chestY0 || y > rig.chestY1) return false;
            int c = px[y * W + x];
            return A(c) > 0 && !(R(c) > 90 && R(c) > B(c) + 6);
        }

        /// <summary>가슴 옷을 1px 위로 (맨 아랫줄은 그대로 남아 늘어난 것처럼 이어짐, 넥타이 아래쪽도 끊기지 않음).</summary>
        static void LiftChest(int[] px, Rig rig)
        {
            var src = (int[])px.Clone();
            for (int y = rig.chestY0; y <= rig.chestY1; y++)
                for (int x = rig.chestX0; x <= rig.chestX1; x++)
                    if (Chest(src, rig, x, y)) px[(y - 1) * W + x] = src[y * W + x];
        }

        /// <summary>물 주기 손 위치 (위에서 센 픽셀, 픽셀 가운데).</summary>
        public static void Hand(Rig rig, int handDX, int handDY, out float x, out float y)
        {
            x = rig.elbowX + handDX * rig.dirX + 0.5f;
            y = rig.elbowY + handDY + 0.5f;
        }

        static int A(int c) => (c >> 24) & 255;
        static int R(int c) => (c >> 16) & 255;
        static int G(int c) => (c >> 8) & 255;
        static int B(int c) => c & 255;
        static bool IsArm(int c) => A(c) > 0 && R(c) > 90 && R(c) >= B(c);
        static bool IsDark(int c) => A(c) > 0 && R(c) < 80 && G(c) < 80;

        static int Mix(int a, int b, float t)
        {
            int r = (int)(R(a) + (R(b) - R(a)) * t), g = (int)(G(a) + (G(b) - G(a)) * t), bl = (int)(B(a) + (B(b) - B(a)) * t);
            return unchecked((int)0xFF000000) | (r << 16) | (g << 8) | bl;
        }

        /// <summary>피부(가장 밝은 팔 색), 테두리(가장 어두운 팔 색), 그늘(둘 사이).</summary>
        static void Colors(int[] src, Rig rig, out int skin, out int outline, out int shade)
        {
            skin = SampleSkin(src, rig);
            outline = SampleOutline(src, rig);
            shade = Mix(skin, outline, 0.22f);
        }

        static int SampleSkin(int[] px, Rig rig)
        {
            int best = unchecked((int)0xFFF7D6E2), bestL = -1;
            for (int y = rig.fCut - 10; y < rig.fCut; y++)
                for (int x = rig.fx0; x <= rig.fx1; x++)
                {
                    int c = px[y * W + x];
                    if (!IsArm(c)) continue;
                    int l = R(c) + G(c) + B(c);
                    if (l > bestL && l < 735) { bestL = l; best = c; }
                }
            return best;
        }

        static int SampleOutline(int[] px, Rig rig)
        {
            int best = unchecked((int)0xFF8C1E3C), bestL = 9999;
            for (int y = rig.fCut - 12; y <= rig.fBottom; y++)
                for (int x = rig.fx0; x <= rig.fx1; x++)
                {
                    int c = px[y * W + x];
                    if (!IsArm(c)) continue;
                    int l = R(c) + G(c) + B(c);
                    if (l < bestL) { bestL = l; best = c; }
                }
            return best;
        }

        /// <summary>
        /// 팔꿈치 (ex, ey) 에서 손 (hx, hy) 까지 아래팔과 손: 테두리 → 피부, 아래쪽 가장자리 한 줄은 그늘.
        /// 손은 팔보다 조금 굵게.
        /// </summary>
        /// <summary>뒷모습: 앞으로 뻗은 아래팔은 몸 뒤라서, 몸 실루엣 바깥 (그 줄의 맨 왼쪽·오른쪽 불투명 픽셀 너머) 으로 나온 곳만 보입니다 (머리·리본 위에 그리지 않음).</summary>
        static void ForearmBehind(int[] px, float ex, float ey, float hx, float hy, int skin, int outline, int shade)
        {
            var arm = (int[])px.Clone();
            Forearm(arm, ex, ey, hx, hy, skin, outline, shade);
            for (int y = 0; y < H; y++)
            {
                int mn = W, mx = -1;
                for (int x = 0; x < W; x++) if (A(px[y * W + x]) != 0) { if (x < mn) mn = x; mx = x; }
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    if (arm[i] != px[i] && A(px[i]) == 0 && (x < mn || x > mx)) px[i] = arm[i];
                }
            }
        }

        static void Forearm(int[] px, float ex, float ey, float hx, float hy, int skin, int outline, int shade)
        {
            Segment(px, null, ex, ey, hx, hy, 2.3f, outline);
            Disc(px, null, hx, hy, 2.6f, outline);
            var mask = new bool[W * H];
            Segment(px, mask, ex, ey, hx, hy, 1.3f, skin);
            Disc(px, mask, hx, hy, 1.6f, skin);
            for (int y = 0; y < H - 1; y++)
                for (int x = 0; x < W; x++)
                    if (mask[y * W + x] && !mask[(y + 1) * W + x] && px[(y + 1) * W + x] == outline)
                        px[y * W + x] = shade;
        }

        /// <summary>줄 cut..bottom 의 팔 픽셀을 지웁니다. 몸통과 겹친 곳은 옆의 옷 색으로 메우고, 잘린 끝에 테두리.</summary>
        static void Cut(int[] px, int x0, int x1, int cut, int bottom, int outline)
        {
            for (int y = cut; y <= bottom && y < H; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int c = px[y * W + x];
                    if (!IsArm(c)) continue;
                    int left = 0; bool darkL = false, darkR = false;
                    for (int k = 1; k < 10 && x - k >= 0; k++)
                    {
                        int l = px[y * W + x - k];
                        if (A(l) == 0) break;
                        if (!IsArm(l)) { if (IsDark(l)) { darkL = true; left = l; } break; }
                    }
                    for (int k = 1; k < 10 && x + k < W; k++)
                    {
                        int r = px[y * W + x + k];
                        if (A(r) == 0) break;
                        if (!IsArm(r)) { darkR = IsDark(r); break; }
                    }
                    px[y * W + x] = darkL && darkR ? left : 0;
                }
            for (int x = x0; x <= x1; x++)
            {
                int c = px[(cut - 1) * W + x];
                if (IsArm(c) && G(c) > 120) px[(cut - 1) * W + x] = outline;
            }
        }

        static void Disc(int[] px, bool[] mask, float cx, float cy, float r, int color)
        {
            for (int y = (int)(cy - r - 1); y <= (int)(cy + r + 1); y++)
                for (int x = (int)(cx - r - 1); x <= (int)(cx + r + 1); x++)
                {
                    if (x < 0 || y < 0 || x >= W || y >= H) continue;
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    if (dx * dx + dy * dy > r * r) continue;
                    px[y * W + x] = color;
                    if (mask != null) mask[y * W + x] = true;
                }
        }

        static void Segment(int[] px, bool[] mask, float x0, float y0, float x1, float y1, float r, int color)
        {
            float len = (float)System.Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
            int steps = (int)(len * 2) + 1;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                Disc(px, mask, x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, r, color);
            }
        }
    }
}
