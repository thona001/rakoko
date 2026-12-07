# 방 바닥과 벽 타일을 직접 그립니다. AI 생성 없음.
# 색은 CatRoomFree 에셋의 차분한 파스텔(크림 바닥, 먼지 낀 모브색 왼쪽 벽, 베이지 오른쪽 벽, 흰 몰딩, 하늘색 유리)에서 골랐습니다.
#   floor_modern.png       : 32x32, 윗면 마름모 가운데 줄 18.5, 옆면 두께 4px, 피벗 (16, 13)
#   wall_modern.png        : 32x34, 블록 높이 16px, 윗면 가운데 줄 8.5, 피벗 (16, 9) (가장 위 블록만 윗면이 보임)
#   wall_modern_base.png   : 맨 아랫단 (흰 걸레받이)
#   wall_window_{L|R}_{lo|hi}_{a|b}.png : 창문 벽 (L = 왼쪽 면 = 오른쪽 뒷벽 r=-1, R = 오른쪽 면 = 왼쪽 뒷벽 c=-1),
#                                         lo = 둘째 단, hi = 셋째 단, a = 창문 첫 블록, b = 다음 블록 (c 또는 r 이 1 큰 쪽)
# 실행 (PowerShell): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\make_room_tiles.ps1)))
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
public static class CatTiles {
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
  static int FaceV(int x, int y, double cy) { int v = 0; while (v < 40 && InDiamond(x, y - v - 1, cy) == false) v++; return v; }

  // CatRoomFree 색
  static readonly Color Cream = C(0xFEFBEC), Cream2 = C(0xF6F1DF), Cream3 = C(0xEFEBDA), Beige = C(0xE7E1CF), Beige2 = C(0xD6D0BF), Beige3 = C(0xC3BEAE);
  static readonly Color Trim = C(0xFDFDEF), Mauve = C(0xC0AAA6), Mauve2 = C(0xAA908B), Mauve3 = C(0x98807C), Mauve4 = C(0x83706D), Mauve5 = C(0x6E5252);
  static readonly Color Glass = C(0xB5D8E0), Glass2 = C(0xD7E3ED), Glass3 = C(0x90B1C6);

  public static void Floor(string path) {
    const double cy = 18.5; const int depth = 4;
    var bmp = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
    double[] endOffset = { 0.15, 0.62, 0.38, 0.86 };
    for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) {
      int r = Region(x, y, cy, depth);
      if (r < 0) continue;
      Color c;
      if (r == 0) {
        // 크림색 마루: 판자 줄만 아주 은은하게
        double u = (x - 15.5) / 16.0 + (y - cy) / 8.0;
        double v = (y - cy) / 8.0 - (x - 15.5) / 16.0;
        double pv = (v + 1) * 2.0;
        int plank = Math.Min(3, (int)Math.Floor(pv));
        double fv = pv - Math.Floor(pv);
        double pu = (u + 1) * 0.5 + endOffset[plank];
        double fu = pu - Math.Floor(pu);
        c = Cream;
        if (fv < 0.12) c = Cream3;
        else if (fu < 0.05) c = Cream2;
      } else {
        c = r == 1 ? Beige : Beige2;
        if (!InDiamond(x, y - depth - 1, cy) && Region(x, y + 1, cy, depth) < 0) c = Mauve;
      }
      bmp.SetPixel(x, y, c);
    }
    bmp.Save(path, ImageFormat.Png); bmp.Dispose();
  }

  // kind: 0 = 벽, 1 = 맨 아랫단 (걸레받이), 2 = 창문 아래쪽, 3 = 창문 위쪽.  windowSide: 창문이 그려질 면 (1 왼쪽, 2 오른쪽)
  // part: 창문은 벽 블록 두 개 너비 — 0 = 앞쪽 블록, 1 = 다음 블록 (면 가로 위치에 16을 더함)
  public static void Wall(string path, int kind, int windowSide, int part) {
    const double cy = 8.5; const int depth = 17;
    var bmp = new Bitmap(32, 34, PixelFormat.Format32bppArgb);
    for (int y = 0; y < 34; y++) for (int px = 0; px < 32; px++) {
      // 맨 왼쪽·오른쪽 열은 마름모 계산상 비어서 블록 사이에 틈이 보이므로 바로 안쪽 열과 같게 채웁니다
      int x = Math.Max(1, Math.Min(30, px));
      int r = Region(x, y, cy, depth);
      if (r < 0) continue;
      Color c;
      if (r == 0) {
        // 벽 윗단: 이어지는 흰 몰딩 (블록 사이 테두리 없음)
        c = Trim;
      } else {
        bool left = r == 1;                       // 왼쪽 면 = 오른쪽 뒷벽(베이지), 오른쪽 면 = 왼쪽 뒷벽(모브)
        int v = FaceV(x, y, cy);
        int u = left ? x : 31 - x;
        c = left ? Beige : Mauve;
        if (Noise(x, y, left ? 5 : 6) > 0.96) c = left ? C(0xE2DCC9) : C(0xBBA4A0); // 아주 옅은 결
        if (kind == 1) {
          if (v >= 13) c = left ? Trim : C(0xEAE3DD);       // 흰 걸레받이
          else if (v == 12) c = left ? Beige2 : Mauve2;
        }
        if (kind >= 2 && r == windowSide) c = Window(u + 16 * part, kind == 3 ? v - 1 : v + 15, left, c);
      }
      bmp.SetPixel(px, y, c);
    }
    bmp.Save(path, ImageFormat.Png); bmp.Dispose();
  }

  // 블록 두 개 (가로 32 x 세로 32) 에 걸친 두꺼운 틀의 창문. 베이지 벽은 흰 틀, 모브 벽은 진한 모브 틀 (CatRoomFree 처럼)
  static Color Window(int u, int V, bool lit, Color wall) {
    const int u0 = 5, u1 = 26, v0 = 4, v1 = 27;
    if (u < u0 || u > u1 || V < v0 || V > v1 + 1) return wall;
    if (V == v1 + 1) return (u > u0) ? (lit ? Beige2 : Mauve3) : wall;            // 틀 아래 그림자
    Color frameOut = lit ? Beige3 : Mauve5, frame = lit ? Trim : Mauve4, frameIn = lit ? Beige : Mauve5;
    if (u == u0 || u == u1 || V == v0 || V == v1) return frameOut;              // 바깥 테두리
    bool inner = u > u0 + 3 && u < u1 - 3 && V > v0 + 3 && V < v1 - 3;
    if (!inner) {
      // 두꺼운 틀: 위·왼쪽은 그늘진 안쪽 면
      if ((V <= v0 + 3 && u > u0 + 1) || (u <= u0 + 3 && V > v0 + 1)) return (V <= v0 + 2 && u <= u0 + 2) ? frame : frameIn;
      return frame;
    }
    // 유리: 하늘색, 위쪽 그늘, 대각선 반짝임
    if (V <= v0 + 5) return Glass3;
    int d = (u + V) % 12;
    if (d == 0 || d == 1) return Glass2;
    return Glass;
  }
}
'@
$art = "C:\Users\guny0\Desktop\유니티\PhotoIdle\Assets\Resources\Art"
[CatTiles]::Floor("$art\floor_modern.png")
[CatTiles]::Wall("$art\wall_modern.png", 0, 0, 0)
[CatTiles]::Wall("$art\wall_modern_base.png", 1, 0, 0)
foreach ($side in 'L', 'R') {
  $face = if ($side -eq 'L') { 1 } else { 2 }
  foreach ($part in 0, 1) {
    $suffix = if ($part -eq 0) { 'a' } else { 'b' }
    [CatTiles]::Wall("$art\wall_window_${side}_lo_$suffix.png", 2, $face, $part)
    [CatTiles]::Wall("$art\wall_window_${side}_hi_$suffix.png", 3, $face, $part)
  }
}
