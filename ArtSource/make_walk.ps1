# 주인공 서 있는 그림(Hero/{방향}.png)으로 4프레임 걷기를 만듭니다. AI 생성 없이 픽셀을 직접 옮깁니다.
#  0: 다리 A 2px 들기 + 몸 1px 위로 + 팔 A 앞 / 팔 B 뒤
#  1: 서기
#  2: 다리 B 들기 + 몸 위로 + 팔 A 뒤 / 팔 B 앞
#  3: 서기
# 다리 범위: x0, x1, 위(치마 밑단 아래 첫 줄), 아래(신발 끝 줄).
# 팔 범위: x0, x1, 어깨 줄(여기서는 안 움직임), 손끝 줄(가장 많이 움직임). 피부색 픽셀만 옮깁니다.
# forward: 그 방향으로 걸을 때 화면에서 손이 앞으로 가는 쪽 (+1 오른쪽, -1 왼쪽).
# 그림을 바꾸면 이 숫자들도 다시 봐야 합니다.
# 실행 (PowerShell): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\make_walk.ps1)))
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
public static class HeroWalkMaker3 {
  static bool Skin(Color c) { return c.A > 0 && c.R >= c.B && c.R >= 0x70; }

  // 팔을 어깨 기준으로 기울이듯 옮깁니다. 손끝 줄에서 swing 픽셀, 어깨 줄에서 0.
  static void Swing(Bitmap o, int[] arm, int swing, int dy) {
    if (swing == 0) return;
    int x0 = arm[0], x1 = arm[1], y0 = arm[2] + dy, y1 = arm[3] + dy;
    for (int y = Math.Max(0, y0); y <= y1 && y < o.Height; y++) {
      int s = (int)Math.Round(swing * (double)(y - y0) / (y1 - y0));
      if (s == 0) continue;
      // 이 줄의 피부 픽셀 묶음(연속 구간)을 원래 줄에서 찾아 옮깁니다 (옮긴 픽셀을 다시 옮기지 않게)
      var row = new Color[o.Width];
      for (int i = 0; i < o.Width; i++) row[i] = o.GetPixel(i, y);
      int x = x0;
      while (x <= x1) {
        if (!Skin(row[x])) { x++; continue; }
        int a = x; while (x <= x1 && Skin(row[x])) x++;
        int b = x - 1;
        // 비는 자리는 팔 뒤쪽 이웃 색으로 채웁니다 (몸이면 몸 색, 바깥이면 투명)
        int behindX = s > 0 ? a - 1 : b + 1;
        Color fill = behindX >= 0 && behindX < o.Width ? row[behindX] : Color.FromArgb(0, 0, 0, 0);
        for (int i = a; i <= b; i++) o.SetPixel(i, y, fill);
        for (int i = a; i <= b; i++) { int tx = i + s; if (tx >= 0 && tx < o.Width) o.SetPixel(tx, y, row[i]); }
      }
    }
  }

  public static void Make(string dir, string d, int[] legA, int[] legB, int[] armA, int[] armB, int forward) {
    const int lift = 2, swing = 2;
    var src = new Bitmap(dir + "\\" + d + ".png");
    int W = src.Width, H = src.Height;
    var px = new Color[W, H];
    for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) px[x, y] = src.GetPixel(x, y);
    src.Dispose();
    int bodyTop = Math.Min(legA[2], legB[2]);
    for (int f = 0; f < 4; f++) {
      var o = new Bitmap(W, H, PixelFormat.Format32bppArgb);
      for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) o.SetPixel(x, y, px[x, y]);
      if (f == 0 || f == 2) {
        // 몸 1px 위로; 다리 바로 위 줄은 그대로 두어 다리가 한 줄 늘어납니다
        for (int y = 1; y < bodyTop; y++) for (int x = 0; x < W; x++) o.SetPixel(x, y - 1, px[x, y]);
        int[] L = f == 0 ? legA : legB;
        for (int x = L[0]; x <= L[1]; x++) for (int y = L[2]; y <= L[3] + 1 && y < H; y++) o.SetPixel(x, y, Color.FromArgb(0, 0, 0, 0));
        for (int x = L[0]; x <= L[1]; x++) for (int y = L[2]; y <= L[3] + 1 && y < H; y++) {
          int ty = y - lift;
          if (ty < L[2]) continue;
          o.SetPixel(x, ty, px[x, y]);
        }
        int sign = f == 0 ? 1 : -1;
        if (armA != null) Swing(o, armA, sign * forward * swing, -1);
        if (armB != null) Swing(o, armB, -sign * forward * swing, -1);
      }
      o.Save(dir + "\\walk_" + d + "_" + f + ".png", ImageFormat.Png);
      o.Dispose();
    }
  }
}
'@
$dir = "C:\Users\guny0\Desktop\유니티\PhotoIdle\Assets\Resources\Art\Hero"
#                                       다리 A           다리 B           팔 A             팔 B            앞쪽
[HeroWalkMaker3]::Make($dir, 'south-west', @(25,34,88,95), @(35,44,89,97), @(40,49,62,79), @(19,27,68,76), -1)
[HeroWalkMaker3]::Make($dir, 'south-east', @(37,44,89,96), @(45,49,89,92), @(33,41,61,81), $null,          1)
[HeroWalkMaker3]::Make($dir, 'north-east', @(37,43,83,90), @(44,52,87,94), @(47,58,58,78), @(33,37,62,70),  1)
[HeroWalkMaker3]::Make($dir, 'north-west', @(30,38,82,90), @(39,48,82,89), @(23,31,60,72), @(47,55,60,69), -1)
