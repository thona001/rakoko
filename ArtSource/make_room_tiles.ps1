# 아늑한 방 바닥(꿀색 원목 마루)과 벽(크림 벽지 + 아래쪽 나무 판자 + 나무 윗단) 타일을 직접 그립니다. AI 생성 없음.
# 색은 Sprout Lands 기본 팔레트(97색) 안에서만 골랐습니다: 테두리는 검정 대신 같은 계열의 진한 색.
#   floor_modern.png       : 32x32, 윗면 마름모 가운데 줄 18.5, 옆면 두께 4px, 피벗 (16, 13)
#   wall_modern.png        : 32x34, 블록 높이 16px, 윗면 가운데 줄 8.5, 피벗 (16, 9) (가장 위 블록만 윗면이 보임)
#   wall_modern_base.png   : 맨 아랫단 (나무 판자 벽)
#   wall_window_{L|R}_{lo|hi}_{a|b}.png : 커튼 달린 창문 벽 (L = 왼쪽 면 = 오른쪽 뒷벽 r=-1, R = 오른쪽 면 = 왼쪽 뒷벽 c=-1),
#                                         lo = 둘째 단, hi = 셋째 단, a = 창문 첫 블록, b = 다음 블록 (c 또는 r 이 1 큰 쪽)
# 실행 (PowerShell): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\make_room_tiles.ps1)))
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
public static class CozyTiles {
  static Color C(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }
  static double Noise(int x, int y, int seed) {
    unchecked { int h = x * 374761393 + y * 668265263 + seed * 1442695041; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 1023) / 511.5 - 1.0; }
  }
  static bool InDiamond(double x, double y, double cy) { return Math.Abs(x - 15.5) / 16.0 + Math.Abs(y - cy) / 8.0 <= 1.0; }
  static int Region(int x, int y, double cy, int depth) {
    if (InDiamond(x, y, cy)) return 0;
    for (int k = 1; k <= depth; k++) if (InDiamond(x, y - k, cy) && y - k >= cy) return x < 16 ? 1 : 2;
    return -1;
  }
  // 옆면 픽셀의 (u, v): u = 면 가로 위치 0..15 (벽 모서리에서 멀어질수록 0), v = 윗면 아래 가장자리에서 몇 줄 아래인지
  static int FaceV(int x, int y, double cy) { int v = 0; while (v < 40 && InDiamond(x, y - v - 1, cy) == false) v++; return v; }

  // 팔레트 (Sprout Lands 기본 팔레트에서)
  static readonly Color W1 = C(0x754C60), W2 = C(0x90625D), W3 = C(0xAA7959), W4 = C(0xB68962), W5 = C(0xC49A6C), W6 = C(0xDCB98A), W7 = C(0xE8CFA6), W8 = C(0xF3E5C2);

  public static void Floor(string path) {
    const double cy = 18.5; const int depth = 4;
    var bmp = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
    double[] endOffset = { 0.15, 0.62, 0.38, 0.86 };
    for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) {
      int r = Region(x, y, cy, depth);
      if (r < 0) continue;
      Color c;
      if (r == 0) {
        double u = (x - 15.5) / 16.0 + (y - cy) / 8.0;
        double v = (y - cy) / 8.0 - (x - 15.5) / 16.0;
        double pv = (v + 1) * 2.0;
        int plank = Math.Min(3, (int)Math.Floor(pv));
        double fv = pv - Math.Floor(pv);
        double pu = (u + 1) * 0.5 + endOffset[plank];
        double fu = pu - Math.Floor(pu);
        c = W6;
        if (Noise(x, y, plank + 3) > 0.95) c = W5;     // 드문 나뭇결 점
        if (fv < 0.12) c = W5;                          // 판자 사이 줄 (은은하게)
        else if (fu < 0.05) c = W5;                     // 판자 끝 이음매
      } else {
        c = r == 1 ? W3 : W2;
        if (!InDiamond(x, y - depth - 1, cy) && Region(x, y + 1, cy, depth) < 0) c = W1;
      }
      bmp.SetPixel(x, y, c);
    }
    bmp.Save(path, ImageFormat.Png); bmp.Dispose();
  }

  // kind: 0 = 벽지, 1 = 나무 판자 (아랫단), 2 = 창문 아래쪽, 3 = 창문 위쪽.  windowSide: 창문이 그려질 면 (1 왼쪽, 2 오른쪽)
  // part: 창문은 벽 블록 두 개 너비 — 0 = 앞쪽 블록, 1 = 다음 블록 (면 가로 위치에 16을 더함)
  public static void Wall(string path, int kind, int windowSide) { Wall(path, kind, windowSide, 0); }
  public static void Wall(string path, int kind, int windowSide, int part) {
    const double cy = 8.5; const int depth = 17;
    var bmp = new Bitmap(32, 34, PixelFormat.Format32bppArgb);
    for (int y = 0; y < 34; y++) for (int x = 0; x < 32; x++) {
      int r = Region(x, y, cy, depth);
      if (r < 0) continue;
      Color c;
      if (r == 0) {
        // 윗단: 나무 뚜껑 + 진한 테두리
        c = W5;
        if (!InDiamond(x - 1, y, cy) || !InDiamond(x + 1, y, cy) || !InDiamond(x, y - 1, cy) || !InDiamond(x, y + 1, cy)) c = W1;
        else if (!InDiamond(x, y - 2, cy)) c = W6;
      } else {
        bool left = r == 1;
        int v = FaceV(x, y, cy);                 // 1..17
        int u = left ? x : 31 - x;               // 0..15, 0 = 바깥쪽
        if (kind == 1) {
          // 세로 나무 판자 (4px 폭) + 위쪽 몰딩
          bool seam = (u % 4) == 0;
          c = left ? (seam ? W4 : W5) : (seam ? W3 : W4);
          if (v <= 2) c = left ? W6 : W5;           // 몰딩 윗면
          else if (v == 3) c = W2;                   // 몰딩 그림자
          if (v >= 16) c = W2;                       // 바닥과 닿는 줄
        } else {
          // 크림 벽지, 작은 점 무늬 (지그재그 배치)
          c = left ? W8 : W7;
          bool dot = ((u + 2) % 6 == 0 && (v + 1) % 6 == 0) || ((u + 5) % 6 == 0 && (v + 4) % 6 == 0);
          if (dot) c = left ? C(0xEDC6B0) : W6;
          if (left && dot) c = C(0xE8B5AC);
          if (kind >= 2 && r == windowSide) c = Window(u + 16 * part, kind == 3 ? v - 1 : v + 15, left, c);
        }
        // 블록 바깥 모서리선 (아주 옅게)
        if (x == 0 || x == 31) c = left ? W6 : W5;
      }
      bmp.SetPixel(x, y, c);
    }
    bmp.Save(path, ImageFormat.Png); bmp.Dispose();
  }

  // 블록 두 개 (가로 32 x 세로 32) 에 걸친 창문 + 분홍 커튼. u = 0..31, V = 위 블록 면 맨 위에서부터 0..31
  static Color Window(int u, int V, bool lit, Color wall) {
    const int u0 = 6, u1 = 25, v0 = 5, v1 = 26;
    // 커튼 봉
    if (V == 3 && u >= 2 && u <= 29) return W2;
    // 커튼 (양옆, 아래로 갈수록 살짝 벌어짐), 주름 줄무늬
    int cw = 4 + (V > 18 ? 1 : 0);
    bool leftCurtain = u >= 3 && u < 3 + cw && V >= 4 && V <= 28;
    bool rightCurtain = u > 28 - cw && u <= 28 && V >= 4 && V <= 28;
    if (leftCurtain || rightCurtain) {
      int k = leftCurtain ? u - 3 : 28 - u;
      if (k == cw - 1 || V == 28) return C(0xBD757E);                       // 커튼 가장자리
      return (k % 2 == 0) ? (lit ? C(0xF3D8C5) : C(0xE8B5AC)) : (lit ? C(0xE8B5AC) : C(0xD99A9A));
    }
    if (u < u0 || u > u1 || V < v0 || V > v1 + 1) return wall;
    if (V == v1 + 1) return (u > u0 && u < u1) ? W2 : wall;                // 창틀 그림자
    bool edge = u == u0 || u == u1 || V == v0 || V == v1;
    if (edge) return W1;                                                    // 바깥 테두리
    bool frame = u == u0 + 1 || u == u1 - 1 || V == v0 + 1 || V == v1 - 1 || V == v1 - 2;
    if (frame) return V >= v1 - 2 ? W6 : (lit ? W5 : W4);                    // 나무 틀, 아래는 창턱
    if (u == 15 || u == 16 || V == 15) return lit ? W4 : W3;                // 십자 창살
    // 유리: 하늘색, 위는 진하게, 대각선 반짝임
    Color glass = V < 10 ? C(0x8CBFC2) : C(0x9BD4C3);
    if (!lit) glass = V < 10 ? C(0x7BA6B4) : C(0x8CBFC2);
    int d = (u + V) % 11;
    if (d == 0 || d == 1) glass = lit ? C(0xD6F1CD) : C(0xB1E0BE);
    return glass;
  }
}
'@
$art = "C:\Users\guny0\Desktop\유니티\PhotoIdle\Assets\Resources\Art"
[CozyTiles]::Floor("$art\floor_modern.png")
[CozyTiles]::Wall("$art\wall_modern.png", 0, 0)
[CozyTiles]::Wall("$art\wall_modern_base.png", 1, 0)
foreach ($side in 'L', 'R') {
  $face = if ($side -eq 'L') { 1 } else { 2 }
  foreach ($part in 0, 1) {
    $suffix = if ($part -eq 0) { 'a' } else { 'b' }
    [CozyTiles]::Wall("$art\wall_window_${side}_lo_$suffix.png", 2, $face, $part)
    [CozyTiles]::Wall("$art\wall_window_${side}_hi_$suffix.png", 3, $face, $part)
  }
}
Remove-Item "$art\wall_window_?_lo.png*", "$art\wall_window_?_hi.png*" -ErrorAction SilentlyContinue
