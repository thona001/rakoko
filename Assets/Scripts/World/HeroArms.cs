namespace PhotoIdle
{
    /// <summary>
    /// 주인공 뒷모습(북동·북서) 그림에 팔 자세를 다시 그립니다: 늘어뜨린 아래팔을 지우고,
    /// 팔꿈치에서 손까지 새 아래팔을 앞쪽(키보드·화분 쪽)으로 뻗어 그립니다.
    /// 픽셀은 ARGB int 배열, 위에서부터 센 줄 (Unity 와 따로 테스트할 수 있게 UnityEngine 을 쓰지 않음).
    /// </summary>
    public static class HeroArms
    {
        public const int W = 80, H = 100;

        /// <summary>한 방향 그림의 팔 정보 (위에서부터 센 픽셀 좌표).</summary>
        public struct Rig
        {
            public int fx0, fx1, fCut, fBottom;   // 앞으로 뻗을 팔: 지울 영역 x 범위와 지우기 시작 줄, 끝 줄
            public int ox0, ox1, oCut, oBottom;   // 다른 팔 (타자 칠 때는 이 팔도 앞으로 뻗어 몸에 가려짐)
            public int elbowX, elbowY;            // 뻗는 팔의 팔꿈치
            public int dirX;                      // 앞쪽이 화면 오른쪽(+1) / 왼쪽(-1)
        }

        public static readonly Rig NorthEast = new Rig
        {
            fx0 = 46, fx1 = 59, fCut = 66, fBottom = 82,
            ox0 = 31, ox1 = 38, oCut = 66, oBottom = 76,
            elbowX = 52, elbowY = 65, dirX = 1,
        };

        public static readonly Rig NorthWest = new Rig
        {
            fx0 = 21, fx1 = 31, fCut = 65, fBottom = 76,
            ox0 = 45, ox1 = 56, oCut = 64, oBottom = 74,
            elbowX = 27, elbowY = 64, dirX = -1,
        };

        public enum Pose { Type, Water }

        /// <summary>
        /// 자세를 그린 새 픽셀 배열. handDX/handDY: 팔꿈치에서 손까지 (앞쪽 = +X, 위 = -Y).
        /// pose == Water 면 다른 팔은 그대로 둡니다.
        /// </summary>
        public static int[] Draw(int[] src, Rig rig, Pose pose, int handDX, int handDY)
        {
            var px = (int[])src.Clone();
            int skin = SampleSkin(src, rig), outline = SampleOutline(src, rig);

            Cut(px, rig.fx0, rig.fx1, rig.fCut, rig.fBottom, outline);
            if (pose == Pose.Type) Cut(px, rig.ox0, rig.ox1, rig.oCut, rig.oBottom, outline);

            float ex = rig.elbowX, ey = rig.elbowY;
            float hx = ex + handDX * rig.dirX, hy = ey + handDY;
            Segment(px, ex, ey, hx, hy, 2.3f, outline);
            Disc(px, hx, hy, 2.6f, outline);
            Segment(px, ex, ey, hx, hy, 1.3f, skin);
            Disc(px, hx, hy, 1.6f, skin);
            return px;
        }

        /// <summary>손 위치 (위에서 센 픽셀).</summary>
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

        static void Disc(int[] px, float cx, float cy, float r, int color)
        {
            for (int y = (int)(cy - r - 1); y <= (int)(cy + r + 1); y++)
                for (int x = (int)(cx - r - 1); x <= (int)(cx + r + 1); x++)
                {
                    if (x < 0 || y < 0 || x >= W || y >= H) continue;
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    if (dx * dx + dy * dy <= r * r) px[y * W + x] = color;
                }
        }

        static void Segment(int[] px, float x0, float y0, float x1, float y1, float r, int color)
        {
            float len = (float)System.Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
            int steps = (int)(len * 2) + 1;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                Disc(px, x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, r, color);
            }
        }
    }
}
