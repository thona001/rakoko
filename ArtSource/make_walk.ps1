# 주인공 서 있는 그림(Hero/{방향}.png)으로 4프레임 걷기를 만듭니다. AI 생성 없이 픽셀을 직접 옮깁니다.
#  0: 다리 A 2px 들기 + 몸 1px 위로 / 1: 서기 / 2: 다리 B 들기 + 몸 위로 / 3: 서기
# 다리 범위: x0, x1, 위(치마 밑단 아래 첫 줄), 아래(신발 끝 줄). 그림을 바꾸면 이 숫자도 다시 봐야 합니다.
# 실행: powershell -ExecutionPolicy Bypass -File ArtSource\make_walk.ps1
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
public static class HeroWalkMaker {
  public static void Make(string dir, string d, int[] a, int[] b, int lift) {
    var src = new Bitmap(dir + "\\" + d + ".png");
    int W = src.Width, H = src.Height;
    var px = new Color[W, H];
    for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) px[x, y] = src.GetPixel(x, y);
    src.Dispose();
    int bodyTop = Math.Min(a[2], b[2]);
    for (int f = 0; f < 4; f++) {
      var o = new Bitmap(W, H, PixelFormat.Format32bppArgb);
      for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) o.SetPixel(x, y, px[x, y]);
      if (f == 0 || f == 2) {
        for (int y = 1; y < bodyTop; y++) for (int x = 0; x < W; x++) o.SetPixel(x, y - 1, px[x, y]);
        int[] L = f == 0 ? a : b;
        for (int x = L[0]; x <= L[1]; x++) for (int y = L[2]; y <= L[3] + 1 && y < H; y++) o.SetPixel(x, y, Color.FromArgb(0, 0, 0, 0));
        for (int x = L[0]; x <= L[1]; x++) for (int y = L[2]; y <= L[3] + 1 && y < H; y++) {
          int ty = y - lift;
          if (ty < L[2]) continue;
          o.SetPixel(x, ty, px[x, y]);
        }
      }
      o.Save(dir + "\\walk_" + d + "_" + f + ".png", ImageFormat.Png);
      o.Dispose();
    }
  }
}
'@
$dir = Join-Path $PSScriptRoot "..\Assets\Resources\Art\Hero" | Resolve-Path
[HeroWalkMaker]::Make($dir, 'south-west', @(25,34,88,95), @(35,44,89,97), 2)
[HeroWalkMaker]::Make($dir, 'south-east', @(37,44,89,96), @(45,49,89,92), 2)
[HeroWalkMaker]::Make($dir, 'north-east', @(37,43,83,90), @(44,52,87,94), 2)
[HeroWalkMaker]::Make($dir, 'north-west', @(30,38,82,90), @(39,48,82,89), 2)
