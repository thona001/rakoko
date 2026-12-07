# 주인공 서 있는 그림(Hero/{방향}.png)으로 8프레임 걷기를 만듭니다. AI 생성 없이 픽셀을 직접 옮깁니다.
#  다리 A를 반 → 끝까지 → 반 들고(팔 A 앞, 팔 B 뒤, 몸 1px 위로) → 서기 → 다리 B로 똑같이 → 서기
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
  static bool Outline(Color c) { return c.A > 0 && !Skin(c) && c.R + c.G + c.B < 0x150; }

  // 팔을 어깨 기준으로 기울이듯 옮깁니다. 손끝 줄에서 swing 픽셀, 어깨 줄에서 0.
  static void Swing(Bitmap o, int[] arm, int swing, int dy) {
    if (swing == 0) return;
    int x0 = arm[0], x1 = arm[1], y0 = arm[2] + dy, y1 = arm[3] + dy;
    int W = o.Width, H = o.Height;
    // 팔 = 범위 안의 피부 + 그 피부에 맞닿은 어두운 외곽선 (손끝 아래 외곽선 줄까지 같이 옮기려고)
    var mask = new bool[W, H];
    for (int y = Math.Max(0, y0); y <= y1 + 1 && y < H; y++)
      for (int x = x0; x <= x1; x++) {
        var c = o.GetPixel(x, y);
        if (y <= y1 && Skin(c)) { mask[x, y] = true; continue; }
        if (!Outline(c)) continue;
        for (int k = 0; k < 4; k++) {
          int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
          if (nx >= x0 && nx <= x1 && ny >= y0 && ny <= y1 && ny < H && Skin(o.GetPixel(nx, ny))) { mask[x, y] = true; break; }
        }
      }
    for (int y = Math.Max(0, y0); y <= y1 + 1 && y < H; y++) {
      int s = (int)Math.Round(swing * (double)(Math.Min(y, y1) - y0) / (y1 - y0));
      if (s == 0) continue;
      // 원래 줄을 먼저 복사해 두고 옮깁니다 (옮긴 픽셀을 다시 옮기지 않게)
      var row = new Color[W];
      for (int i = 0; i < W; i++) row[i] = o.GetPixel(i, y);
      // 한 줄의 팔은 외곽선 때문에 여러 조각으로 나뉠 수 있어서, 처음부터 끝까지 한 덩어리로 옮깁니다
      int a = -1, b = -1;
      for (int i = x0; i <= x1; i++) if (mask[i, y]) { if (a < 0) a = i; b = i; }
      if (a >= 0) {
        // 손끝이 범위 밖으로 조금 삐져나와도 이어진 피부는 같이 옮깁니다
        while (a - 1 >= 0 && Skin(row[a - 1])) a--;
        while (b + 1 < o.Width && Skin(row[b + 1])) b++;
        // 팔 양옆의 어두운 외곽선 한 픽셀도 같이 옮깁니다 (안 그러면 외곽선 색이 번져 보입니다)
        if (a - 1 >= 0 && Outline(row[a - 1])) a--;
        if (b + 1 < o.Width && Outline(row[b + 1])) b++;
        // 비는 자리는 팔 뒤쪽 이웃 색으로 채웁니다 (몸이면 몸 색, 바깥이면 투명)
        int behindX = s > 0 ? a - 1 : b + 1;
        Color fill = behindX >= 0 && behindX < o.Width ? row[behindX] : Color.FromArgb(0, 0, 0, 0);
        for (int i = a; i <= b; i++) o.SetPixel(i, y, fill);
        for (int i = a; i <= b; i++) { int tx = i + s; if (tx >= 0 && tx < o.Width) o.SetPixel(tx, y, row[i]); }
      }
    }
  }

  // 8프레임 한 주기: 다리 A 반 → A 끝까지 → A 반 → 서기 → 다리 B 반 → B 끝까지 → B 반 → 서기
  // {어느 다리(1=A, -1=B, 0=없음), 얼마나(0, 1=반, 2=끝까지)}
  static readonly int[,] Cycle = { {1,1}, {1,2}, {1,1}, {0,0}, {-1,1}, {-1,2}, {-1,1}, {0,0} };

  public static void Make(string dir, string d, int[] legA, int[] legB, int[] armA, int[] armB, int forward, int lift, int swing) {
    var src = new Bitmap(dir + "\\" + d + ".png");
    int W = src.Width, H = src.Height;
    var px = new Color[W, H];
    for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) px[x, y] = src.GetPixel(x, y);
    src.Dispose();
    int bodyTop = Math.Min(legA[2], legB[2]);
    for (int f = 0; f < Cycle.GetLength(0); f++) {
      int side = Cycle[f, 0], amt = Cycle[f, 1];
      var o = new Bitmap(W, H, PixelFormat.Format32bppArgb);
      for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) o.SetPixel(x, y, px[x, y]);
      if (side != 0) {
        int legLift = lift * amt / 2, armSwing = swing * amt / 2;
        // 몸 1px 위로; 다리 바로 위 줄은 그대로 두어 다리가 한 줄 늘어납니다
        for (int y = 1; y < bodyTop; y++) for (int x = 0; x < W; x++) o.SetPixel(x, y - 1, px[x, y]);
        int[] L = side > 0 ? legA : legB;
        for (int x = L[0]; x <= L[1]; x++) for (int y = L[2]; y <= L[3] + 1 && y < H; y++) o.SetPixel(x, y, Color.FromArgb(0, 0, 0, 0));
        for (int x = L[0]; x <= L[1]; x++) for (int y = L[2]; y <= L[3] + 1 && y < H; y++) {
          int ty = y - legLift;
          if (ty < L[2]) continue;
          o.SetPixel(x, ty, px[x, y]);
        }
        if (armA != null) Swing(o, armA, side * forward * armSwing, -1);
        if (armB != null) Swing(o, armB, -side * forward * armSwing, -1);
      }
      o.Save(dir + "\\walk_" + d + "_" + f + ".png", ImageFormat.Png);
      o.Dispose();
    }
  }
}
'@
$dir = "C:\Users\guny0\Desktop\유니티\PhotoIdle\Assets\Resources\Art\Hero"
$lift = 4    # 다리를 끝까지 들 때 올라가는 픽셀 (반 동작은 절반)
$swing = 4   # 손끝이 끝까지 흔들릴 때 옆으로 가는 픽셀 (반 동작은 절반)
Get-ChildItem $dir -Filter 'walk_*.png' | Remove-Item   # 프레임 수가 바뀌어도 예전 프레임이 남지 않게
#                                       다리 A           다리 B           팔 A             팔 B            앞쪽
[HeroWalkMaker3]::Make($dir, 'south-west', @(25,34,88,95), @(35,44,89,97), @(40,49,62,79), @(19,27,68,76), -1, $lift, $swing)
[HeroWalkMaker3]::Make($dir, 'south-east', @(37,44,89,96), @(45,49,89,92), @(33,41,61,81), $null,          1, $lift, $swing)
[HeroWalkMaker3]::Make($dir, 'north-east', @(37,43,83,90), @(44,52,87,94), @(47,58,58,78), @(33,37,62,70),  1, $lift, $swing)
[HeroWalkMaker3]::Make($dir, 'north-west', @(30,38,82,90), @(39,48,82,89), @(23,31,60,72), @(47,55,60,69), -1, $lift, $swing)
