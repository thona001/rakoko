# 주인공 서 있는 그림(Hero/{방향}.png)으로 의자에 앉은 그림(Hero/sit_{방향}.png)을 만듭니다. AI 생성 없이 픽셀을 직접 그립니다.
#  - 윗몸(허리 위)은 서 있는 그림과 같은 자리 그대로 (타자 칠 때 팔을 그리는 HeroArms 가 같은 자리를 씀). 팔도 그대로
#  - 하반신도 앉은 자세로: 치마를 허리에서부터 앞으로 눕혀서(아래로 갈수록 앞쪽으로 밀고 세로는 줄임) 무릎 위를 덮은 모양으로
#  - 다리는 무릎을 쭉 편 채로 앞으로 뻗음: 치마 밑단 아래로 맨살(치마와 스타킹 사이) → 스타킹 → 앞코가 위로 선 구두
#    앞모습(남동·남서): 다리가 카메라 쪽(화면 아래 비스듬히)으로 나옴
#    뒷모습(북동·북서): 치마 뒤(엉덩이)만 방석 위에 눌리고, 다리는 몸 너머로 뻗어서 구두 끝만 옆으로 보임
#  - 앉으면 치마 밑단이 방석에 눌려 양옆으로 1픽셀씩 퍼짐
# 아이소메트릭에서 수평으로 앞을 향한 길이 L 은 화면에서 가로 L, 세로 L/2 (2:1 기울기).
# 몸 전체를 의자 높이로 내리는 것은 게임 코드(SeatDrop)가 합니다.
# 치마와 다리는 비어 있는 곳에만 그려서 팔이 늘 앞에 있습니다. 먼 다리를 먼저 그립니다.
# 그림을 바꾸면 아래 숫자들(허리 줄, 다리 시작 줄, 엉덩이 자리)도 다시 봐야 합니다.
# 실행 (PowerShell): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\make_sit.ps1)))
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
public static class HeroSitMaker {
  // 주인공 그림에서 뽑은 색
  static readonly Color Skin = Color.FromArgb(255, 0xF6, 0xBD, 0xD3);
  static readonly Color SkinShade = Color.FromArgb(255, 0xEA, 0x9A, 0xB6);
  static readonly Color Stocking = Color.FromArgb(255, 0x4E, 0x31, 0x43);
  static readonly Color StockingLight = Color.FromArgb(255, 0x6A, 0x46, 0x5B);
  static readonly Color Shoe = Color.FromArgb(255, 0x24, 0x27, 0x39);
  static readonly Color ShoeLight = Color.FromArgb(255, 0x3D, 0x41, 0x60);
  static readonly Color Line = Color.FromArgb(255, 0x08, 0x0D, 0x17);

  // 살색·팔 테두리(진한 자주) = 팔이나 허벅지. 치마(남색·검정)와 사슬(회색)은 아님
  static bool SkinLike(Color c) { return c.A > 0 && c.R >= c.B && c.R >= 0x70 && c.R > c.G + 20; }

  /// waist: 치마가 시작하는 줄. legStart: 치마 밑단 아래 첫 줄 (여기부터 서 있는 다리를 지움).
  /// skirtRows: 앉은 치마의 세로 줄 수. shear: 치마 밑단이 옆으로 밀리는 픽셀 (앞쪽).
  /// erase: 더 지울 상자들 (x0, x1, y0, y1, 살색만=1 / 전부=0). hips: 다리마다 엉덩이 (x, y), 먼 다리 먼저.
  /// (fx, fy): 엉덩이 → 발목 (무릎을 편 다리). skinT: 다리에서 맨살이 끝나는 곳 (0..1). front: 앞모습이면 구두 앞코가 위로.
  public static void Make(string src, string dst, int waist, int legStart, int skirtRows, int shear, int[] erase,
                          int[] hips, double fx, double fy, double skinT, bool front) {
    Bitmap orig;
    using (var b = new Bitmap(src)) orig = new Bitmap(b);
    int W = orig.Width, H = orig.Height;
    var o = new Bitmap(orig);

    // 1) 서 있는 다리를 지움
    for (int y = legStart; y < H; y++)
      for (int x = 0; x < W; x++)
        o.SetPixel(x, y, Color.Transparent);

    // 1-1) 치마 밑으로 삐져나온 허벅지 살 등
    if (erase != null)
      for (int i = 0; i + 4 < erase.Length; i += 5)
        for (int y = erase[i + 2]; y <= erase[i + 3]; y++)
          for (int x = erase[i]; x <= erase[i + 1]; x++) {
            var c = o.GetPixel(x, y);
            if (erase[i + 4] == 0 || SkinLike(c)) o.SetPixel(x, y, Color.Transparent);
          }

    // 2) 치마를 앞으로 눕힘: 치마 픽셀을 떼어 내고, 아래로 갈수록 앞쪽으로 밀고 세로를 줄여서 다시 그림 (팔 뒤)
    var skirt = new Color[W, H]; var isSkirt = new bool[W, H];
    for (int y = waist; y < legStart; y++)
      for (int x = 0; x < W; x++) {
        var c = o.GetPixel(x, y);
        if (c.A == 0 || SkinLike(c)) continue;
        skirt[x, y] = c; isSkirt[x, y] = true;
        o.SetPixel(x, y, Color.Transparent);
      }
    var moved = new bool[W, H];
    int span = Math.Max(1, legStart - 1 - waist);
    for (int y = waist; y < legStart; y++) {
      double p = (double)(y - waist) / span;
      int ny = waist + (int)Math.Round(p * (skirtRows - 1));
      int dx = (int)Math.Round(p * shear);
      for (int x = 0; x < W; x++) {
        if (!isSkirt[x, y]) continue;
        int nx = x + dx;
        if (nx < 0 || nx >= W || ny >= H) continue;
        if (o.GetPixel(nx, ny).A > 0 && !moved[nx, ny]) continue;   // 팔이 앞
        o.SetPixel(nx, ny, skirt[x, y]); moved[nx, ny] = true;
      }
    }
    int hem = waist + skirtRows;   // 앉은 치마 밑단 아래 첫 줄

    // 2-1) 치마 밑단이 방석에 눌려 퍼짐: 아래 3줄의 양 끝을 1픽셀씩 바깥으로
    for (int y = hem - 3; y < hem; y++) {
      int a = -1, c = -1;
      for (int x = 0; x < W; x++) if (moved[x, y]) { if (a < 0) a = x; c = x; }
      if (a < 0) continue;
      if (a > 0 && o.GetPixel(a - 1, y).A == 0) o.SetPixel(a - 1, y, o.GetPixel(a, y));
      if (c < W - 1 && o.GetPixel(c + 1, y).A == 0) o.SetPixel(c + 1, y, o.GetPixel(c, y));
    }

    // 3) 무릎을 편 다리: 비어 있는 곳(과 먼저 그린 다리 위)에만 → 치마·팔·몸이 앞
    var leg = new bool[W, H];
    for (int i = 0; i + 1 < hips.Length; i += 2)
      DrawLeg(o, leg, hips[i] + 0.5, hips[i + 1] + 0.5, fx, fy, skinT, front);

    o.Save(dst, ImageFormat.Png);
    o.Dispose(); orig.Dispose();
  }

  // 다리 하나: 엉덩이 h 에서 발목 h + f 까지 굵기 2.7 막대 (테두리 1) + 끝에 구두
  static void DrawLeg(Bitmap o, bool[,] leg, double hx, double hy, double fx, double fy, double skinT, bool front) {
    int W = o.Width, H = o.Height;
    double len2 = fx * fx + fy * fy, len = Math.Sqrt(len2);
    double ux = fx / len, uy = fy / len;
    // 구두: 무릎을 펴면 발끝이 위로 섬 (앞모습). 뒷모습은 몸 너머라 앞쪽으로 둥글게
    double sx = hx + fx + ux * 0.8, sy = hy + fy + uy * 0.8 + (front ? -1.6 : 0);
    double rA = front ? 2.6 : 3.0, rB = front ? 3.4 : 2.4;   // 가로, 세로 반지름
    const double R = 2.7;
    var paint = new Color?[W, H];
    for (int y = 0; y < H; y++)
      for (int x = 0; x < W; x++) {
        double px = x + 0.5, py = y + 0.5;
        double t = ((px - hx) * fx + (py - hy) * fy) / len2;
        double tc = Math.Max(0, Math.Min(1, t));
        double dx = px - (hx + fx * tc), dy = py - (hy + fy * tc);
        double d = Math.Sqrt(dx * dx + dy * dy);
        // 다리 윗면 (화면 위쪽 = 빛 받는 쪽)
        double nx = -uy, ny = ux; if (ny > 0) { nx = -nx; ny = -ny; }
        double side = dx * nx + dy * ny;
        Color? c = null;
        if (d <= R + 1.0 && t > -0.3) {
          if (d > R) c = Line;
          else if (t < skinT) c = side < -1.3 ? SkinShade : Skin;
          else if (t < skinT + 0.07) c = SkinShade;                 // 스타킹 윗단
          else c = side > 1.2 ? StockingLight : Stocking;
        }
        double ex = (px - sx) / rA, ey = (py - sy) / rB, q = ex * ex + ey * ey;
        if (q <= 1) c = (py - sy) < -rB * 0.35 && (px - sx) < 0.5 ? ShoeLight : Shoe;
        else if (q <= 1.6) c = Line;
        paint[x, y] = c;
      }
    for (int y = 0; y < H; y++)
      for (int x = 0; x < W; x++) {
        if (!paint[x, y].HasValue) continue;
        if (o.GetPixel(x, y).A > 0 && !leg[x, y]) continue;
        o.SetPixel(x, y, paint[x, y].Value);
        leg[x, y] = true;
      }
  }
}
'@

$hero = Join-Path (Get-Location) 'Assets\Resources\Art\Hero'
# 방향, 허리 줄, 다리 시작 줄, 앉은 치마 줄 수, 치마 밑단 밀림, 지울 상자들, 엉덩이들 (먼 다리 먼저), 발목까지 (dx, dy), 맨살 끝, 앞모습
# 앞모습: 다리 길이 13 (허벅지 7 + 종아리 6) → 화면 (13, 6.5). 치마는 허벅지 위를 덮어 밑단이 앞으로 6 밀림
# 뒷모습: 치마 뒤(엉덩이)는 거의 그 자리에서 눌리기만, 다리는 몸 너머로 뻗음
$dirs = @(
  @('south-west', 72, 84, 9, -6, @(21, 44, 80, 83, 1), @(30, 78, 38, 80), -13, 6.5, 0.42, $true),     # 화면 오른쪽 다리가 가까움
  @('south-east', 72, 84, 9, 6, @(35, 58, 80, 83, 1), @(49, 78, 41, 80), 13, 6.5, 0.42, $true),      # 남서를 좌우로 뒤집은 그림이라 숫자도 뒤집음 (화면 왼쪽 다리가 가까움)
  @('north-east', 68, 81, 11, 2, @(33, 39, 78, 80, 0, 33, 49, 77, 80, 1, 50, 54, 79, 80, 1), @(39, 71, 47, 73), 13, -6.5, 0.3, $false),
  @('north-west', 67, 80, 11, -2, @(40, 50, 76, 79, 0, 26, 50, 75, 79, 1), @(44, 70, 35, 72), -13, -6.5, 0.3, $false)
)
foreach ($d in $dirs) {
  $src = Join-Path $hero ($d[0] + '.png')
  $dst = Join-Path $hero ('sit_' + $d[0] + '.png')
  [HeroSitMaker]::Make($src, $dst, $d[1], $d[2], $d[3], $d[4], [int[]]$d[5], [int[]]$d[6], [double]$d[7], [double]$d[8], [double]$d[9], [bool]$d[10])
  Write-Output ('sit_' + $d[0] + '.png')
  if ($d[10]) {
    $closed = Join-Path $hero ('idle_blink_' + $d[0] + '_0.png')
    $dst = Join-Path $hero ('sit_blink_' + $d[0] + '.png')
    [HeroSitMaker]::Make($closed, $dst, $d[1], $d[2], $d[3], $d[4], [int[]]$d[5], [int[]]$d[6], [double]$d[7], [double]$d[8], [double]$d[9], $true)
  }
}
