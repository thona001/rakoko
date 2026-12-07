# 현대식 방 바닥(원목 마루)과 벽(크림색 벽지, 걸레받이) 타일을 직접 그립니다. AI 생성 없음.
# 기존 floor.png / wall.png 와 같은 모양(32x32, 2:1 아이소메트릭)이라 WorldBuilder 의 피벗을 그대로 씁니다.
#   floor_modern.png  : 윗면 마름모 가운데 줄 18.5, 옆면 두께 4px
#   wall_modern.png   : 32x34, 블록 높이 16px, 윗면 가운데 줄 8.5, 피벗 (16, 9) (가장 위 블록만 윗면이 보임)
#   wall_modern_base.png : 맨 아랫단 (걸레받이)
# 실행 (PowerShell): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\make_room_tiles.ps1)))
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
public static class RoomTiles {
  static Color C(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }
  static Color Shade(Color c, int d) {
    return Color.FromArgb(255, Math.Max(0, Math.Min(255, c.R + d)), Math.Max(0, Math.Min(255, c.G + d)), Math.Max(0, Math.Min(255, c.B + d)));
  }
  // 작은 결정적 잡음 (-1..1)
  static double Noise(int x, int y, int seed) {
    unchecked { int h = x * 374761393 + y * 668265263 + seed * 1442695041; h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 1023) / 511.5 - 1.0; }
  }
  static bool InDiamond(double x, double y, double cy) { return Math.Abs(x - 15.5) / 16.0 + Math.Abs(y - cy) / 8.0 <= 1.0; }

  // 블록 모양: 윗면 마름모(가운데 cy) + 아래로 depth 만큼 내려온 옆면
  static int Region(int x, int y, double cy, int depth) {
    if (InDiamond(x, y, cy)) return 0;                          // 윗면
    // 옆면: 윗면 아래쪽 가장자리를 depth 만큼 내린 범위
    for (int k = 1; k <= depth; k++) if (InDiamond(x, y - k, cy) && y - k >= cy) return x < 16 ? 1 : 2; // 1 왼쪽(밝음), 2 오른쪽(어두움)
    return -1;
  }

  public static void Floor(string path) {
    const double cy = 18.5; const int depth = 4;
    var light = C(0xDDB68B); var mid = C(0xD4AC80); var dark = C(0xCAA175); var seam = C(0xA9805A);
    var sideL = C(0xA27A54); var sideR = C(0x87623F); var edge = C(0x6E4E33);
    var bmp = new Bitmap(32, 32, PixelFormat.Format32bppArgb);
    double[] endOffset = { 0.15, 0.62, 0.38, 0.86 };   // 판자마다 이음매 위치
    for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) {
      int r = Region(x, y, cy, depth);
      if (r < 0) continue;
      Color c;
      if (r == 0) {
        double u = (x - 15.5) / 16.0 + (y - cy) / 8.0;   // 판자가 놓인 방향 (-1..1)
        double v = (y - cy) / 8.0 - (x - 15.5) / 16.0;   // 판자 폭 방향 (-1..1)
        double pv = (v + 1) * 2.0;                       // 판자 4장 (타일 하나에)
        int plank = Math.Min(3, (int)Math.Floor(pv));
        double fv = pv - Math.Floor(pv);
        double pu = (u + 1) * 0.5 + endOffset[plank];
        double fu = pu - Math.Floor(pu);
        Color baseC = plank % 2 == 0 ? mid : (plank == 1 ? light : dark);
        double grain = Noise(x / 3, y, plank) * 4 + Noise(x, y, 7) * 2;
        c = Shade(baseC, (int)grain);
        if (fv < 0.12) c = seam;                         // 판자 사이 줄
        else if (fu < 0.05) c = Shade(seam, 14);         // 판자 끝 이음매
      } else {
        c = Shade(r == 1 ? sideL : sideR, (int)(Noise(x, y, 3) * 4));
        if (!InDiamond(x, y - depth - 1, cy) && Region(x, y + 1, cy, depth) < 0) c = edge; // 아래 테두리
      }
      bmp.SetPixel(x, y, c);
    }
    bmp.Save(path, ImageFormat.Png); bmp.Dispose();
  }

  // 벽 그림은 32x34: 옆면을 17줄로 내려서 위에 쌓인 블록이 아래 블록 윗면을 빈틈없이 덮게 합니다 (피벗 (16, 9))
  public static void Wall(string path, bool baseboard) {
    const double cy = 8.5; const int depth = 17;
    var top = C(0xC9B9A3); var faceL = C(0xEDE2D0); var faceR = C(0xD4C6B2);
    var stripeL = C(0xE5D8C4); var stripeR = C(0xCBBCA7); var cap = C(0x9F8E78);
    var board = C(0xF7F4EE); var boardR = C(0xE3DED4); var boardLine = C(0xA8998A);
    var bmp = new Bitmap(32, 34, PixelFormat.Format32bppArgb);
    for (int y = 0; y < 34; y++) for (int x = 0; x < 32; x++) {
      int r = Region(x, y, cy, depth);
      if (r < 0) continue;
      Color c;
      if (r == 0) {
        c = Shade(top, (int)(Noise(x, y, 11) * 3));
        // 윗면 테두리를 진하게 (벽 위 끝선)
        if (!InDiamond(x - 1, y, cy) || !InDiamond(x + 1, y, cy) || !InDiamond(x, y - 1, cy) || !InDiamond(x, y + 1, cy)) c = cap;
      } else {
        bool left = r == 1;
        // 세로 줄무늬 벽지 (4px 간격)
        bool stripe = (x / 2) % 2 == 0;
        c = left ? (stripe ? stripeL : faceL) : (stripe ? stripeR : faceR);
        c = Shade(c, (int)(Noise(x, y, left ? 5 : 6) * 2));
        if (baseboard) {
          // 옆면 아래 가장자리에서 몇 줄 위인지
          int up = 0; while (up < 6 && Region(x, y + up + 1, cy, depth) > 0) up++;
          if (up < 3) c = left ? board : boardR;
          else if (up == 3) c = boardLine;
        }
      }
      bmp.SetPixel(x, y, c);
    }
    bmp.Save(path, ImageFormat.Png); bmp.Dispose();
  }
}
'@
$art = "C:\Users\guny0\Desktop\유니티\PhotoIdle\Assets\Resources\Art"
[RoomTiles]::Floor("$art\floor_modern.png")
[RoomTiles]::Wall("$art\wall_modern.png", $false)
[RoomTiles]::Wall("$art\wall_modern_base.png", $true)
