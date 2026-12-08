# 주인공 서 있는 그림(Hero/{방향}.png)으로 의자에 앉은 그림(Hero/sit_{방향}.png)을 만듭니다. AI 생성 없이 픽셀을 직접 그립니다.
#  - 윗몸은 서 있는 그림과 같은 자리 그대로 (타자 칠 때 팔을 그리는 HeroArms 가 같은 자리를 씀)
#  - 서 있는 다리를 지우고, 다리를 몸과 직각으로 앞으로 쭉 뻗은 모습을 그림 (짧은 다리라 귀엽게)
#    앞모습(남동·남서): 치마 밑에서 카메라 쪽(아래 비스듬히)으로 뻗은 허벅지 → 스타킹 → 구두
#    뒷모습(북동·북서): 다리가 몸 너머로 뻗어서 몸에 가려지고, 구두 끝만 옆으로 살짝 보임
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
  static readonly Color Shoe = Color.FromArgb(255, 0x24, 0x27, 0x39);
  static readonly Color ShoeLight = Color.FromArgb(255, 0x3D, 0x41, 0x60);
  static readonly Color Line = Color.FromArgb(255, 0x08, 0x0D, 0x17);

  /// legStart: 이 줄부터 서 있는 다리를 지움. erase: 더 지울 상자들 (x0, x1, y0, y1, 살색만=1 / 전부=0).
  /// hips: 다리마다 엉덩이 (x, y), 먼 다리 먼저. fx, fy: 엉덩이에서 발끝까지 (앞으로 뻗은 방향).
  public static void Make(string src, string dst, int legStart, int hemRows, int[] erase, int[] hips, double fx, double fy) {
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

    // 3) 앞으로 뻗은 다리: 몸(원래 픽셀)은 건드리지 않고 빈 곳과 먼저 그린 다리 위에만
    var leg = new bool[W, H];
    for (int i = 0; i + 1 < hips.Length; i += 2) DrawLeg(o, leg, hips[i] + 0.5, hips[i + 1] + 0.5, fx, fy);

    o.Save(dst, ImageFormat.Png);
    o.Dispose();
  }

  // 다리 하나: 엉덩이 h 에서 발 h + f 까지 굵기 3 의 막대 (테두리 1) + 끝에 구두
  static void DrawLeg(Bitmap o, bool[,] leg, double hx, double hy, double fx, double fy) {
    int W = o.Width, H = o.Height;
    double len2 = fx * fx + fy * fy, len = Math.Sqrt(len2);
    double sx = hx + fx, sy = hy + fy;   // 구두 가운데
    const double R = 2.7, Rs = 2.8;
    var paint = new Color?[W, H];
    for (int y = 0; y < H; y++)
      for (int x = 0; x < W; x++) {
        double px = x + 0.5, py = y + 0.5;
        double t = ((px - hx) * fx + (py - hy) * fy) / len2;
        double tc = Math.Max(0, Math.Min(1, t));
        double dx = px - (hx + fx * tc), dy = py - (hy + fy * tc);
        double d = Math.Sqrt(dx * dx + dy * dy);
        double ds = Math.Sqrt((px - sx) * (px - sx) + (py - sy) * (py - sy));
        // 다리 위쪽 가장자리 (화면 위쪽 = 빛 받는 쪽): 다리 방향에 수직인 쪽 중 위
        double nx = -fy / len, ny = fx / len; if (ny > 0) { nx = -nx; ny = -ny; }
        double side = dx * nx + dy * ny;   // + = 위쪽
        Color? c = null;
        if (d <= R + 1.0 && t > -0.2) {
          if (d > R) c = Line;
          else if (t < 0.32) c = side > 1.2 ? Skin : (side < -1.4 ? SkinShade : Skin);
          else if (t < 0.38) c = SkinShade;                      // 스타킹 윗단
          else c = side > 1.4 ? StockingLight : Stocking;
        }
        if (ds <= Rs + 1.0) {
          if (ds > Rs) c = Line;
          else c = (px - sx) * nx + (py - sy) * ny > 1.3 ? ShoeLight : Shoe;
        }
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
# 아이소메트릭에서 앞으로 뻗은 다리는 화면에서 가로 2 : 세로 1 기울기 (다리 길이 10).
# 두 엉덩이도 몸의 좌우 축을 따라 가로 2 : 세로 1 로 놓여서 가까운 다리가 조금 아래.
# 뒷모습은 엉덩이를 몸 안쪽(위)에 두어 허벅지가 치마 밑으로 삐져나오지 않게, 서 있던 허벅지 살도 지움.
# 방향, 다리 시작 줄, 치마 퍼짐 줄 수, 지울 상자들, 엉덩이들 (먼 다리 먼저), 발까지 (dx, dy)
$dirs = @(
  @('south-west', 84, 3, @(), @(29, 83, 37, 86), -10, 5),                                     # 카메라 왼쪽 아래로 뻗음. 화면 오른쪽 다리가 가까움
  @('south-east', 86, 3, @(), @(47, 84, 39, 87), 10, 5),                                      # 카메라 오른쪽 아래로. 화면 왼쪽 다리가 가까움
  @('north-east', 81, 3, @(33, 39, 78, 80, 0, 33, 49, 77, 80, 1, 50, 54, 79, 80, 1), @(39, 74, 47, 76), 10, -5),        # 몸 너머 오른쪽 위로 (구두 끝만 보임)
  @('north-west', 80, 3, @(40, 50, 76, 79, 0, 26, 50, 75, 79, 1), @(44, 74, 34, 76), -10, -5) # 몸 너머 왼쪽 위로
)
foreach ($d in $dirs) {
  $src = Join-Path $hero ($d[0] + '.png')
  $dst = Join-Path $hero ('sit_' + $d[0] + '.png')
  [HeroSitMaker]::Make($src, $dst, $d[1], $d[2], [int[]]$d[3], [int[]]$d[4], [double]$d[5], [double]$d[6])
  Write-Output ('sit_' + $d[0] + '.png')
}
