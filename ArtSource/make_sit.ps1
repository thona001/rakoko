# 주인공 서 있는 그림(Hero/{방향}.png)으로 의자에 앉은 그림(Hero/sit_{방향}.png)을 만듭니다. AI 생성 없이 픽셀을 직접 그립니다.
#  - 윗몸은 서 있는 그림과 같은 자리 그대로 (타자 칠 때 팔을 그리는 HeroArms 가 같은 자리를 씀)
#  - 서 있는 다리를 지우고, 사람이 의자에 앉은 자세로 다시 그림:
#    허벅지는 방석 위에 수평으로 앞을 향하고, 무릎에서 직각으로 꺾여 종아리가 아래로 늘어짐, 끝에 구두
#    (치비라도 다리 비율은 서 있는 그림과 같게: 허벅지 8, 종아리 6~7 픽셀)
#    앞모습(남동·남서): 허벅지가 카메라 쪽(화면 아래 비스듬히)으로 나오고 종아리가 무릎에서 곧게 아래로
#    뒷모습(북동·북서): 허벅지는 몸에 가려 안 보이고, 몸 너머 무릎에서 늘어진 종아리와 구두가 옆으로 보임
#  - 앉으면 치마 밑단이 방석에 눌려 양옆으로 1픽셀씩 퍼짐
# 몸 전체를 의자 높이로 내리는 것은 게임 코드(SeatDrop)가 합니다.
# 다리는 비어 있는 곳(과 먼저 그린 다리 위)에만 그려서 치마·몸이 늘 다리 앞에 있습니다. 먼 다리를 먼저 그립니다.
# 그림을 바꾸면 아래 숫자들(다리 시작 줄, 엉덩이 자리)도 다시 봐야 합니다.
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
  static readonly Color StockingDark = Color.FromArgb(255, 0x3A, 0x22, 0x32);
  static readonly Color Shoe = Color.FromArgb(255, 0x24, 0x27, 0x39);
  static readonly Color ShoeLight = Color.FromArgb(255, 0x3D, 0x41, 0x60);
  static readonly Color Line = Color.FromArgb(255, 0x08, 0x0D, 0x17);

  const double ThighR = 3.0, ShinR = 2.4;   // 허벅지가 종아리보다 굵음

  /// legStart: 이 줄부터 서 있는 다리를 지움. erase: 더 지울 상자들 (x0, x1, y0, y1, 살색만=1 / 전부=0).
  /// hips: 다리마다 엉덩이 (x, y), 먼 다리 먼저. (tx, ty): 엉덩이 → 무릎 (수평으로 앞). shin: 무릎 → 발목 (곧게 아래).
  /// (sx, sy): 구두 앞코 방향 (앞). thighs: 허벅지를 그릴지 (뒷모습은 몸에 가려서 안 그림).
  public static void Make(string src, string dst, int legStart, int hemRows, int[] erase, int[] hips,
                          double tx, double ty, double shin, double sx, double sy, bool thighs) {
    Bitmap o;
    using (var b = new Bitmap(src)) o = new Bitmap(b);
    int W = o.Width, H = o.Height;

    // 1) 서 있는 다리를 지움
    for (int y = legStart; y < H; y++)
      for (int x = 0; x < W; x++)
        o.SetPixel(x, y, Color.Transparent);

    // 1-1) 치마 밑으로 삐져나온 허벅지 살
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
      int left = FindRunStart(o, y, (a + c) / 2), right = FindRunEnd(o, y, (a + c) / 2);
      if (left > 0 && o.GetPixel(left - 1, y).A == 0) o.SetPixel(left - 1, y, o.GetPixel(left, y));
      if (right < W - 1 && o.GetPixel(right + 1, y).A == 0) o.SetPixel(right + 1, y, o.GetPixel(right, y));
    }

    // 3) 앉은 다리: 몸(원래 픽셀)은 건드리지 않고 빈 곳과 먼저 그린 다리 위에만
    var leg = new bool[W, H];
    for (int i = 0; i + 1 < hips.Length; i += 2)
      DrawLeg(o, leg, hips[i] + 0.5, hips[i + 1] + 0.5, tx, ty, shin, sx, sy, thighs);

    o.Save(dst, ImageFormat.Png);
    o.Dispose();
  }

  // 점 p 에서 선분 a-b 까지 거리와 선분 위 위치 t (0..1)
  static double Seg(double px, double py, double ax, double ay, double bx, double by, out double t, out double side) {
    double vx = bx - ax, vy = by - ay, l2 = vx * vx + vy * vy;
    t = Math.Max(0, Math.Min(1, ((px - ax) * vx + (py - ay) * vy) / l2));
    double dx = px - (ax + vx * t), dy = py - (ay + vy * t);
    // side: 선분에 수직인 방향 중 화면 위(빛 받는 쪽)로의 거리
    double l = Math.Sqrt(l2), nx = -vy / l, ny = vx / l;
    if (ny > 0 || (ny == 0 && nx > 0)) { nx = -nx; ny = -ny; }
    side = dx * nx + dy * ny;
    return Math.Sqrt(dx * dx + dy * dy);
  }

  // 다리 하나 = 허벅지(엉덩이 → 무릎, 수평) + 종아리(무릎 → 발목, 수직)를 한 덩어리로 칠하고 테두리, 그 위에 구두
  static void DrawLeg(Bitmap o, bool[,] leg, double hx, double hy, double tx, double ty, double shin, double sx, double sy, bool thighs) {
    int W = o.Width, H = o.Height;
    double kx = hx + tx, ky = hy + ty;          // 무릎
    double ax = kx, ay = ky + shin;             // 발목
    double sl = Math.Sqrt(sx * sx + sy * sy); sx /= sl; sy /= sl;
    double cx = ax + sx * 1.6, cy = ay + sy * 1.6 + 0.6;   // 구두 가운데 (발목에서 앞으로)
    var paint = new Color?[W, H];
    for (int y = 0; y < H; y++)
      for (int x = 0; x < W; x++) {
        double px = x + 0.5, py = y + 0.5, t1 = 0, s1 = 0, t2, s2;
        double d1 = thighs ? Seg(px, py, hx, hy, kx, ky, out t1, out s1) : 1e9;
        double d2 = Seg(px, py, kx, ky, ax, ay, out t2, out s2);
        bool inThigh = d1 <= ThighR, inShin = d2 <= ShinR;
        Color? c = null;
        if (inThigh) {
          // 엉덩이 쪽은 맨살 (치마와 스타킹 사이), 그다음 스타킹 윗단, 스타킹. 허벅지 윗면은 밝게
          if (t1 < 0.3) c = s1 < -1.5 ? SkinShade : Skin;
          else if (t1 < 0.4) c = SkinShade;
          else c = s1 > 1.3 ? StockingLight : Stocking;
        } else if (inShin) {
          // 종아리: 빛은 왼쪽 위, 오른쪽 가장자리는 어둡게
          double off = px - kx;
          c = off < -1.2 ? StockingLight : off > 1.2 ? StockingDark : Stocking;
        } else if (d1 <= ThighR + 1 || d2 <= ShinR + 1) c = Line;

        // 구두: 앞코가 앞을 향한 둥근 덩어리 (가로 3.4, 세로 2.4)
        double ex = px - cx, ey = py - cy;
        double ua = ex * sx + ey * sy, ub = -ex * sy + ey * sx;   // 앞코 방향 / 옆
        double q = (ua * ua) / (3.4 * 3.4) + (ub * ub) / (2.4 * 2.4);
        if (q <= 1) c = (ey < -0.8) ? ShoeLight : Shoe;
        else if (q <= 1.75 && !(inShin || inThigh)) c = Line;
        else if (q <= 1.75 && ey > 0) c = Line;
        paint[x, y] = c;
      }
    for (int y = 0; y < H; y++)
      for (int x = 0; x < W; x++) {
        if (!paint[x, y].HasValue) continue;
        if (o.GetPixel(x, y).A > 0 && !leg[x, y]) continue;   // 몸이 앞
        o.SetPixel(x, y, paint[x, y].Value);
        leg[x, y] = true;
      }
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
# 아이소메트릭에서 수평으로 앞을 향한 허벅지는 화면에서 가로 2 : 세로 1 기울기 (길이 8 → 가로 8, 세로 4), 종아리는 곧게 아래로 6~7 (그림 아래 끝에 걸리지 않게 앞모습은 6).
# 두 엉덩이도 몸의 좌우 축을 따라 놓여서 카메라에 가까운 다리가 조금 아래.
# 방향, 다리 시작 줄, 치마 퍼짐 줄 수, 지울 상자들, 엉덩이들 (먼 다리 먼저), 허벅지 (dx, dy), 종아리 길이, 구두 앞코 방향, 허벅지 그림
$dirs = @(
  @('south-west', 84, 3, @(), @(29, 83, 37, 85), -8, 4, 6, -2, 1, $true),     # 카메라 왼쪽 아래를 봄. 화면 오른쪽 다리가 가까움
  @('south-east', 86, 3, @(), @(46, 84, 39, 86), 8, 4, 6, 2, 1, $true),       # 카메라 오른쪽 아래를 봄. 화면 왼쪽 다리가 가까움
  @('north-east', 81, 3, @(33, 39, 78, 80, 0, 33, 49, 77, 80, 1, 50, 54, 79, 80, 1), @(39, 78, 47, 80), 8, -4, 7, 2, -1, $false),   # 몸 너머 오른쪽 위로
  @('north-west', 80, 3, @(40, 50, 76, 79, 0, 26, 50, 75, 79, 1), @(44, 77, 35, 79), -8, -4, 7, -2, -1, $false)                     # 몸 너머 왼쪽 위로
)
foreach ($d in $dirs) {
  $src = Join-Path $hero ($d[0] + '.png')
  $dst = Join-Path $hero ('sit_' + $d[0] + '.png')
  [HeroSitMaker]::Make($src, $dst, $d[1], $d[2], [int[]]$d[3], [int[]]$d[4], [double]$d[5], [double]$d[6], [double]$d[7], [double]$d[8], [double]$d[9], [bool]$d[10])
  Write-Output ('sit_' + $d[0] + '.png')
}
