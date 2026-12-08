# 오른쪽 아래를 보는 주인공(Hero/south-east.png)의 머리카락·리본 자리를 기본 그림(south-west.png)에 맞춥니다. AI 생성 없이 픽셀을 옮깁니다.
#  기본 그림에서는 라벤더색 머리 다발과 금색 리본이 주인공의 왼쪽(화면 오른쪽)에 있고, 오른쪽 머리는 남색뿐입니다.
#  원래 south-east 그림은 라벤더 다발이 반대쪽(화면 왼쪽, 가까운 쪽)에 있고 리본이 정수리 가운데에 조금만 보였습니다.
#  1) 화면 왼쪽 라벤더 다발 → 남색으로 (기본 그림의 오른쪽 머리처럼)
#  2) 같은 다발 모양을 좌우로 뒤집어 화면 오른쪽(먼 쪽) 머리 뒤에 늘어뜨림 (머리·몸에 가려지는 곳은 안 그림)
#  3) 정수리 가운데 리본 조각을 지우고, 기본 그림의 리본(나비 모양 + 늘어진 끈)을 머리 오른쪽 뒤에 붙여 더 잘 보이게
# 원본: ArtSource/hero_south-east_orig.png → 결과: Assets/Resources/Art/Hero/south-east.png
# 그다음 make_walk.ps1 (걷기·숨쉬기 프레임), make_sit.ps1 (앉은 그림) 을 다시 실행합니다.
# 실행 (PowerShell): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\fix_hero_se.ps1)))
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
public static class HeroSeFix {
  static int Rgb(Color c) { return (c.R << 16) | (c.G << 8) | c.B; }
  static bool Ribbon(Color c) { return c.A > 0 && c.R - c.B > 50 && c.G > c.B && c.R < 0xF0; }
  static readonly int[] Lavender = { 0xAFB8F5, 0x9DAAE6, 0x7C87C2, 0x4D5883, 0x444FAF };
  static readonly int[] Navy     = { 0x242739, 0x242739, 0x1D1F2F, 0x131422, 0x131422 };
  static readonly int[] LockKeep = { 0xAFB8F5, 0x9DAAE6, 0x7C87C2, 0x4D5883, 0x444FAF, 0x080D17, 0x1D1F2F, 0x131422, 0x242739 };

  public static void Make(string orig, string sw, string dst, int[] lockBox, int mirrorSum, int lockDy,
                          int[] topRibbon, int[] bowBox, int bowDx, int bowDy, int[] tailBox, int tailDx, int tailDy) {
    Bitmap o; using (var b = new Bitmap(orig)) o = new Bitmap(b);
    var src = new Bitmap(o);
    Bitmap s; using (var b = new Bitmap(sw)) s = new Bitmap(b);
    int W = o.Width, H = o.Height;

    // 1) 가까운 쪽 라벤더 → 남색
    for (int y = lockBox[2]; y <= lockBox[3]; y++)
      for (int x = lockBox[0]; x <= lockBox[1]; x++) {
        int i = Array.IndexOf(Lavender, Rgb(o.GetPixel(x, y)));
        if (i >= 0) o.SetPixel(x, y, Color.FromArgb(255, Color.FromArgb(Navy[i])));
      }

    // 3-1) 정수리 가운데 리본 조각 지우기 (머리 위로 튀어나온 부분이라 지워도 머리 테두리는 그대로)
    for (int y = topRibbon[2]; y <= topRibbon[3]; y++)
      for (int x = topRibbon[0]; x <= topRibbon[1]; x++)
        if (Ribbon(o.GetPixel(x, y))) o.SetPixel(x, y, Color.Transparent);

    // 2) 먼 쪽에 라벤더 다발 (좌우 뒤집음): 비어 있는 곳에만
    var lk = new bool[W, H];
    for (int y = lockBox[2]; y <= lockBox[3]; y++)
      for (int x = lockBox[0]; x <= lockBox[1]; x++) {
        var c = src.GetPixel(x, y);
        if (c.A == 0 || Array.IndexOf(LockKeep, Rgb(c)) < 0) continue;
        int nx = mirrorSum - x, ny = y + lockDy;
        if (nx < 0 || nx >= W || ny < 0 || ny >= H || o.GetPixel(nx, ny).A > 0) continue;
        o.SetPixel(nx, ny, c); lk[nx, ny] = true;
      }

    // 3-2) 기본 그림의 리본 끈 (머리 뒤, 다발 앞)과 나비 리본 (머리 뒤): 비어 있거나 방금 그린 다발 위에만
    Paste(o, s, lk, tailBox, tailDx, tailDy);
    Paste(o, s, lk, bowBox, bowDx, bowDy);

    o.Save(dst, ImageFormat.Png);
    o.Dispose(); src.Dispose(); s.Dispose();
  }

  static void Paste(Bitmap o, Bitmap s, bool[,] over, int[] box, int dx, int dy) {
    int W = o.Width, H = o.Height;
    for (int y = box[2]; y <= box[3]; y++)
      for (int x = box[0]; x <= box[1]; x++) {
        var c = s.GetPixel(x, y);
        if (!Ribbon(c)) continue;
        int nx = x + dx, ny = y + dy;
        if (nx < 0 || nx >= W || ny < 0 || ny >= H) continue;
        if (o.GetPixel(nx, ny).A > 0 && !over[nx, ny]) continue;
        o.SetPixel(nx, ny, c); over[nx, ny] = true;
      }
  }
}
'@
$art = Join-Path (Get-Location) 'Assets\Resources\Art\Hero'
$orig = Join-Path (Get-Location) 'ArtSource\hero_south-east_orig.png'
#                                                             라벤더 다발 상자     뒤집기 x합 아래로  정수리 리본         나비 리본(기본 그림)  옮김      리본 끈(기본 그림)    옮김
[HeroSeFix]::Make($orig, "$art\south-west.png", "$art\south-east.png", @(19, 31, 49, 74), 89, 0, @(32, 45, 0, 7), @(52, 70, 1, 26), 5, 0, @(55, 65, 50, 71), 6, -4)
'south-east.png'
