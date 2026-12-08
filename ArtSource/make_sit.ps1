# 주인공 뒷모습(Hero/north-east.png, north-west.png)으로 의자에 앉은 그림(Hero/sit_{방향}.png)을 만듭니다. AI 생성 없이 픽셀을 직접 옮깁니다.
#  - 윗몸은 서 있는 그림과 같은 자리 그대로 (타자 칠 때 팔을 그리는 HeroArms 가 같은 자리를 씀)
#  - 서 있는 다리를 지우고, 무릎을 굽혀 앞으로 내민 종아리(스타킹)만 치마 밑에 짧게 보이게 옮김
#    (뒤에서 보면 허벅지는 몸에 가려 안 보이고, 의자 앞으로 늘어뜨린 종아리가 치마 아래로 살짝 보임)
#  - 앉으면 치마 밑단이 방석에 눌려 양옆으로 1픽셀씩 퍼짐
# 몸 전체를 의자 높이로 내리는 것은 게임 코드(SeatDrop)가 합니다.
# 다리 범위: 다리 시작 줄(치마 밑단 바로 아래), 남길 줄(살색 허벅지는 버리고 스타킹부터), 옮김 (dx: 바라보는 쪽, dy: 위로).
# 그림을 바꾸면 이 숫자들도 다시 봐야 합니다.
# 실행 (PowerShell): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\make_sit.ps1)))
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
public static class HeroSitMaker {
  public static void Make(string src, string dst, int legStart, int keepFrom, int dx, int dy, int hemRows, int[] erase) {
    Bitmap o;
    using (var b = new Bitmap(src)) o = new Bitmap(b);
    int W = o.Width, H = o.Height;
    var orig = new Bitmap(o);

    // 1) 서 있는 다리를 지움
    for (int y = legStart; y < H; y++)
      for (int x = 0; x < W; x++)
        o.SetPixel(x, y, Color.Transparent);

    // 1-1) 치마 밑으로 삐져나온 허벅지 살 (앉으면 뒤에서 안 보임). 상자마다 x0, x1, y0, y1, 살색만(1)/전부(0)
    if (erase != null)
      for (int i = 0; i + 4 < erase.Length; i += 5)
        for (int y = erase[i + 2]; y <= erase[i + 3]; y++)
          for (int x = erase[i]; x <= erase[i + 1]; x++) {
            var c = o.GetPixel(x, y);
            if (erase[i + 4] == 0 || (c.A > 0 && c.R >= c.B && c.R >= 0x70)) o.SetPixel(x, y, Color.Transparent);
          }

    // 2) 치마 밑단이 방석에 눌려 퍼짐: 아래 hemRows 줄의 양 끝을 1픽셀씩 바깥으로
    for (int y = legStart - hemRows; y < legStart; y++) {
      int a = -1, c = -1;
      for (int x = 0; x < W; x++) if (o.GetPixel(x, y).A > 0) { if (a < 0) a = x; c = x; }
      if (a < 0) continue;
      // 치마 양 끝만 (머리카락·팔이 따로 떨어져 있으면 건드리지 않게, 이어진 덩어리의 끝)
      int left = FindRunStart(o, y, (a + c) / 2), right = FindRunEnd(o, y, (a + c) / 2);
      if (left > 0 && o.GetPixel(left - 1, y).A == 0) o.SetPixel(left - 1, y, o.GetPixel(left, y));
      if (right < W - 1 && o.GetPixel(right + 1, y).A == 0) o.SetPixel(right + 1, y, o.GetPixel(right, y));
    }

    // 3) 종아리: 스타킹 부분만 앞으로·위로 옮겨서 치마 뒤(아래)로 살짝 보이게. 치마·몸이 늘 앞
    for (int y = keepFrom; y < H; y++)
      for (int x = 0; x < W; x++) {
        var p = orig.GetPixel(x, y);
        if (p.A == 0) continue;
        int nx = x + dx, ny = y - dy;
        if (nx < 0 || nx >= W || ny < 0 || ny >= H) continue;
        if (o.GetPixel(nx, ny).A == 0) o.SetPixel(nx, ny, p);
      }

    o.Save(dst, ImageFormat.Png);
    o.Dispose(); orig.Dispose();
  }

  static int FindRunStart(Bitmap o, int y, int x) {
    if (o.GetPixel(x, y).A == 0) return x;
    while (x - 1 >= 0 && o.GetPixel(x - 1, y).A > 0) x--;
    return x;
  }
  static int FindRunEnd(Bitmap o, int y, int x) {
    if (o.GetPixel(x, y).A == 0) return x;
    while (x + 1 < o.Width && o.GetPixel(x + 1, y).A > 0) x++;
    return x;
  }
}
'@

$hero = Join-Path (Get-Location) 'Assets\Resources\Art\Hero'
# 방향, 다리 시작 줄, 남길 줄, dx, dy, 치마 퍼짐 줄 수, 지울 상자들 (x0, x1, y0, y1, 살색만=1 / 전부=0)
$dirs = @(
  @('north-east', 81, 84, 3, 6, 3, @(33, 39, 78, 80, 0)),   # 오른쪽 위를 봄: 종아리가 오른쪽으로. 왼쪽 허벅지 끝 지움
  @('north-west', 80, 82, -3, 6, 3, @(40, 50, 76, 79, 0, 40, 50, 75, 75, 1))   # 왼쪽 위를 봄: 종아리가 왼쪽으로. 치마 밑 허벅지 살 지움
)
foreach ($d in $dirs) {
  $src = Join-Path $hero ($d[0] + '.png')
  $dst = Join-Path $hero ('sit_' + $d[0] + '.png')
  [HeroSitMaker]::Make($src, $dst, $d[1], $d[2], $d[3], $d[4], $d[5], [int[]]$d[6])
  Write-Output ('sit_' + $d[0] + '.png')
}
