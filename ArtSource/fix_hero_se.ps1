# 오른쪽 아래를 보는 주인공(Hero/south-east.png)의 머리카락·리본 자리를 기본 그림(south-west.png)에 맞춥니다. AI 생성 없이 픽셀을 옮깁니다.
#  기본 그림에서는 묶은 머리(라벤더·남색 다발 + 리본 끈)와 나비 리본이 주인공의 왼쪽 귀 뒤에 있습니다.
#  오른쪽 아래를 볼 때 주인공의 왼쪽은 먼 쪽(화면 오른쪽)이라 귀가 머리에 가려 안 보입니다.
#  1) 화면 왼쪽(보이는 귀 아래·뒤)에 늘어진 긴 머리와 귀 뒤로 조그맣게 삐져나온 머리를 지움 (귀 밑 테두리는 다시 그림)
#  2) 정수리 가운데 리본 조각을 지움
#  3) 기본 그림의 묶은 머리(귀 높이부터 아래)를 안 보이는 귀 뒤에 붙임: 머리·몸에 가려지는 곳은 안 그려서
#     머리 옆으로 삐져나온 만큼만 보임
#  4) 나비 리본: 기본 그림의 위쪽 날개(크게)와, 아래쪽 날개를 조금 작게 줄여 반대쪽으로 펼친 날개를 머리 위에 붙임
#     → 이 방향에서도 날개 두 개가 보여서 나비 리본으로 보임 (작은 날개가 먼 쪽이라 큰 날개 뒤)
# 원본: ArtSource/hero_south-east_orig.png → 결과: Assets/Resources/Art/Hero/south-east.png
# 그다음 make_walk.ps1 (걷기·숨쉬기 프레임), make_sit.ps1 (앉은 그림) 을 다시 실행합니다.
# 실행 (PowerShell): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\fix_hero_se.ps1)))
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
public static class HeroSeFix2 {
  static int Rgb(Color c) { return (c.R << 16) | (c.G << 8) | c.B; }
  static bool Ribbon(Color c) { return c.A > 0 && ((c.R - c.B > 50 && c.G > c.B && c.R < 0xF0) || Rgb(c) == 0x5B352A); }
  static readonly int[] Hair = { 0xAFB8F5, 0x9DAAE6, 0x7C87C2, 0x4D5883, 0x444FAF, 0x080D17, 0x1D1F2F, 0x131422, 0x242739 };
  static readonly int[] EarSkin = { 0xF5D8E6, 0xF6BDD3, 0xE893AA, 0xCD788F };
  static readonly Color EarLine = Color.FromArgb(255, 0x7F, 0x26, 0x36);
  // 살색·귀 테두리 (묶은 머리를 떼어 올 때 기본 그림의 귀는 빼기)
  static bool Skinish(Color c) { return c.R > c.B + 10 && !Ribbon(c); }

  public static void Make(string orig, string sw, string dst, int[] erase, int[] topRibbon,
                          int[] tail, int tailDx, int tailDy,
                          int[] wingA, int aDx, int aDy,
                          int[] wingB, int bSx, int bSy, int bDx, int bDy, double bScale) {
    Bitmap o; using (var b = new Bitmap(orig)) o = new Bitmap(b);
    Bitmap s; using (var b = new Bitmap(sw)) s = new Bitmap(b);
    int W = o.Width, H = o.Height;

    // 1) 보이는 귀 쪽 머리 지우기 (머리카락 색만, 귀·몸은 그대로). 지운 자리 바로 위가 귀 살이면 귀 밑 테두리
    for (int i = 0; i + 3 < erase.Length; i += 4)
      for (int y = erase[i + 2]; y <= erase[i + 3]; y++)
        for (int x = erase[i]; x <= erase[i + 1]; x++) {
          if (Array.IndexOf(Hair, Rgb(o.GetPixel(x, y))) < 0) continue;
          bool earAbove = y > 0 && Array.IndexOf(EarSkin, Rgb(o.GetPixel(x, y - 1))) >= 0;
          o.SetPixel(x, y, earAbove ? EarLine : Color.Transparent);
        }

    // 2) 정수리 가운데 리본 조각
    for (int y = topRibbon[2]; y <= topRibbon[3]; y++)
      for (int x = topRibbon[0]; x <= topRibbon[1]; x++)
        if (Ribbon(o.GetPixel(x, y))) o.SetPixel(x, y, Color.Transparent);

    // 3) 묶은 머리 (기본 그림에서 그대로): 비어 있는 곳에만 → 머리·몸 뒤
    for (int y = tail[2]; y <= tail[3]; y++)
      for (int x = tail[0]; x <= tail[1]; x++) {
        var c = s.GetPixel(x, y);
        if (c.A == 0 || Skinish(c)) continue;
        Put(o, x + tailDx, y + tailDy, c);
      }

    // 4) 나비 리본: 큰 날개 먼저, 작은 날개는 그 뒤 (비어 있는 곳에만)
    for (int y = wingA[2]; y <= wingA[3]; y++)
      for (int x = wingA[0]; x <= wingA[1]; x++) {
        var c = s.GetPixel(x, y);
        if (Ribbon(c)) Put(o, x + aDx, y + aDy, c);
      }
    // 작은 날개: 기본 그림의 (bSx, bSy) 를 (bDx, bDy) 에 두고 bScale 배로 줄임 (가장 가까운 픽셀)
    int w = (int)Math.Ceiling((wingB[1] - wingB[0] + 1) * bScale) + 2, h = (int)Math.Ceiling((wingB[3] - wingB[2] + 1) * bScale) + 2;
    int ox = bDx + (int)Math.Floor((wingB[0] - bSx) * bScale) - 1, oy = bDy + (int)Math.Floor((wingB[2] - bSy) * bScale) - 1;
    for (int ty = oy; ty < oy + h; ty++)
      for (int tx = ox; tx < ox + w; tx++) {
        int sx = bSx + (int)Math.Floor((tx - bDx + 0.5) / bScale), sy = bSy + (int)Math.Floor((ty - bDy + 0.5) / bScale);
        if (sx < wingB[0] || sx > wingB[1] || sy < wingB[2] || sy > wingB[3]) continue;
        var c = s.GetPixel(sx, sy);
        if (Ribbon(c)) Put(o, tx, ty, c);
      }

    o.Save(dst, ImageFormat.Png);
    o.Dispose(); s.Dispose();
  }

  static void Put(Bitmap o, int x, int y, Color c) {
    if (x < 0 || x >= o.Width || y < 0 || y >= o.Height || o.GetPixel(x, y).A > 0) return;
    o.SetPixel(x, y, c);
  }
}
'@
$art = Join-Path (Get-Location) 'Assets\Resources\Art\Hero'
$orig = Join-Path (Get-Location) 'ArtSource\hero_south-east_orig.png'
[HeroSeFix2]::Make($orig, "$art\south-west.png", "$art\south-east.png",
  @(12, 32, 53, 76,   14, 25, 50, 52),     # 지울 머리: 보이는 귀 아래 긴 머리, 귀 뒤로 삐져나온 머리
  @(32, 45, 0, 7),                         # 정수리 리본 조각
  @(56, 73, 38, 74), 4, 1,                 # 묶은 머리 (기본 그림 상자), 옮김
  @(54, 62, 3, 17), -5, -3,                # 큰 날개 (기본 그림 위쪽 날개), 옮김
  @(55, 68, 18, 25), 57, 19, 56, 5, 0.75)  # 작은 날개 (기본 그림 아래쪽 날개), 기준점 → 놓을 자리, 크기
'south-east.png'
