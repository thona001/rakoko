# 침대에 누워 자는 주인공 머리(Hero/sleep.png, Hero/sleep_back.png)를 만듭니다. AI 생성 없이 픽셀을 돌립니다.
#  - 앞모습 침대: 눈 감은 숨쉬기 그림(idle_blink_south-east_0, 얼굴이 카메라 쪽)의 머리를 정수리가 침대 머리판 쪽(화면 오른쪽 위, 아이소 2:1 기울기)을
#    향하게 돌림 → 베개를 베고 누운 모습. 턱 아래(몸)는 볼록한 이불이 덮습니다.
#  - 좌우로 돌린 침대는 그림을 뒤집지 않고 반대 방향 그림(남서·북서)을 반대로 돌린 것을 씀 (사이드 포니테일이 늘 캐릭터 왼쪽)
#  - 뒷모습 침대 (머리판이 카메라 쪽): 뒤통수 그림(idle_north-east_0)을 정수리가 카메라 쪽(화면 왼쪽 아래)을 향하게 돌림
# 돌릴 때는 도트가 깨지지 않게 RotSprite 방식: Scale2x 를 세 번(8배) 해서 매끈하게 키운 다음 돌리고, 가장 가까운 점으로 다시 줄입니다.
# 게임 코드(HeroSpriteSet)는 아래에 찍히는 턱 위치를 피벗으로 씁니다. 그림을 바꾸면 그 숫자(SleepPivot, SleepBackPivot)도 맞춥니다.
# 침대 그림 위에 얹어 본 미리보기: -preview 폴더 (-fx -fy / -bx -by: 턱이 놓일 침대 픽셀).
# 실행 (PowerShell): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\make_sleep.ps1)))
param([string]$preview = '', [double]$fx = 58.5, [double]$fy = 33.5, [double]$bx = 35.5, [double]$by = 44.5)
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
public static class HeroSleepMaker {
  // Scale2x (EPX): 픽셀 하나를 2x2 로, 이웃이 같은 방향의 대각선은 매끈하게
  static Color[,] Scale2x(Color[,] s) {
    int w = s.GetLength(0), h = s.GetLength(1);
    var d = new Color[w * 2, h * 2];
    Func<int, int, Color> P = (x, y) => s[Math.Max(0, Math.Min(w - 1, x)), Math.Max(0, Math.Min(h - 1, y))];
    for (int y = 0; y < h; y++)
      for (int x = 0; x < w; x++) {
        Color e = s[x, y], a = P(x, y - 1), b = P(x + 1, y), c = P(x - 1, y), dd = P(x, y + 1);
        d[2 * x, 2 * y]         = c == a && c != dd && a != b ? a : e;
        d[2 * x + 1, 2 * y]     = a == b && a != c && b != dd ? b : e;
        d[2 * x, 2 * y + 1]     = dd == c && dd != b && c != a ? c : e;
        d[2 * x + 1, 2 * y + 1] = b == dd && b != a && dd != c ? dd : e;
      }
    return d;
  }

  /// src 의 위 rows 줄을 (chinX, chinY) 를 중심으로 deg 도(화면에서 시계 방향) 돌린 그림을 dst 에 저장. 턱이 놓인 픽셀 좌표(왼쪽 위 기준, 소수)를 돌려줌.
  public static string Make(string src, string dst, int rows, double chinX, double chinY, double deg, bool hairOnly) {
    Color[,] s;
    int w, h;
    using (var b = new Bitmap(src)) {
      w = b.Width; h = Math.Min(rows, b.Height);
      s = new Color[w, h];
      for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
        var c = b.GetPixel(x, y);
        // hairOnly: 살색·귀 테두리는 빼고 머리카락(과 리본)만 — 머리판 위로 귀만 분홍 점처럼 튀어나오지 않게
        if (hairOnly && c.R > c.B + 10 && !(c.R - c.B > 50 && c.G > c.B && c.R < 0xF0)) c = Color.Transparent;
        s[x, y] = c;
      }
    }
    var big = Scale2x(Scale2x(Scale2x(s)));
    const int K = 8;
    double a = deg * Math.PI / 180, cs = Math.Cos(a), sn = Math.Sin(a);
    // 돌린 뒤 크기: 네 모서리를 돌려서
    double minX = 1e9, minY = 1e9, maxX = -1e9, maxY = -1e9;
    foreach (var p in new[] { new[] { 0.0, 0.0 }, new[] { (double)w, 0.0 }, new[] { 0.0, (double)h }, new[] { (double)w, (double)h } }) {
      double dx = p[0] - chinX, dy = p[1] - chinY;
      double rx = dx * cs - dy * sn, ry = dx * sn + dy * cs;
      minX = Math.Min(minX, rx); maxX = Math.Max(maxX, rx); minY = Math.Min(minY, ry); maxY = Math.Max(maxY, ry);
    }
    int ox = (int)Math.Floor(minX) - 1, oy = (int)Math.Floor(minY) - 1;
    int W = (int)Math.Ceiling(maxX) - ox + 2, H = (int)Math.Ceiling(maxY) - oy + 2;
    var o = new Bitmap(W, H, PixelFormat.Format32bppArgb);
    for (int y = 0; y < H; y++)
      for (int x = 0; x < W; x++) {
        // 새 그림의 픽셀 가운데 → 턱 기준 → 거꾸로 돌려서 원본(8배) 자리
        double dx = x + 0.5 + ox, dy = y + 0.5 + oy;
        double sx = dx * cs + dy * sn + chinX, sy = -dx * sn + dy * cs + chinY;
        int bx = (int)Math.Floor(sx * K), by = (int)Math.Floor(sy * K);
        if (bx < 0 || by < 0 || bx >= w * K || by >= h * K) continue;
        var c = big[bx, by];
        if (c.A > 0) o.SetPixel(x, y, c);
      }
    o.Save(dst, ImageFormat.Png);
    o.Dispose();
    return string.Format("{0:0.##}, {1:0.##} ({2}x{3})", -ox, -oy, W, H);
  }

  /// 미리보기: 침대 그림(방 도트 = 주인공 도트 2개)을 2배로 키우고 층마다 얹어 봅니다. layers = 그림 경로, 머리는 (head, headX, headY = 턱 자리).
  public static void Preview(string outp, string[] below, string head, double pivotX, double pivotY, double atX, double atY, bool flip, bool mirrorHead, string[] above) {
    Bitmap bed0 = new Bitmap(below[0]);
    int W = bed0.Width * 2, H = bed0.Height * 2;
    var o = new Bitmap(W, H, PixelFormat.Format32bppArgb);
    Action<string> Room = p => {
      using (var b = new Bitmap(p))
        for (int y = 0; y < b.Height; y++) for (int x = 0; x < b.Width; x++) {
          var c = b.GetPixel(x, y); if (c.A == 0) continue;
          int X = flip ? b.Width - 1 - x : x;
          for (int k = 0; k < 4; k++) o.SetPixel(X * 2 + k % 2, y * 2 + k / 2, c);
        }
    };
    foreach (var p in below) Room(p);
    using (var hb = new Bitmap(head)) {
      double ax = atX * 2, ay = atY * 2;   // 턱이 놓일 자리 (주인공 도트)
      if (flip) ax = W - ax;
      for (int y = 0; y < hb.Height; y++) for (int x = 0; x < hb.Width; x++) {
        var c = hb.GetPixel(x, y); if (c.A == 0) continue;
        double hx = mirrorHead ? -(x + 0.5 - pivotX) : (x + 0.5 - pivotX);
        int X = (int)Math.Floor(ax + hx), Y = (int)Math.Floor(ay + (y + 0.5 - pivotY));
        if (X >= 0 && Y >= 0 && X < W && Y < H) o.SetPixel(X, Y, c);
      }
    }
    foreach (var p in above) Room(p);
    var big = new Bitmap(W * 3, H * 3);
    using (var g = Graphics.FromImage(big)) {
      g.Clear(Color.FromArgb(255, 190, 186, 178));
      g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
      g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
      g.DrawImage(o, 0, 0, W * 3, H * 3);
    }
    big.Save(outp);
    bed0.Dispose(); o.Dispose(); big.Dispose();
  }
}
'@
$hero = Join-Path (Get-Location) 'Assets\Resources\Art\Hero'
# 아이소 2:1 기울기: 침대의 머리 → 발 방향은 화면에서 (-2, 1). 정수리(위쪽)를 (2, -1) 로 돌리려면 시계 방향 63.43도
$tilt = [Math]::Atan2(2, 1) * 180 / [Math]::PI
# 앞모습: 눈 감은 남동 그림 위 56줄 (턱 아래 옷깃은 이불 속), 턱 = (41, 55.5). 남동 얼굴은 화면 오른쪽을 보니
# 돌리면 얼굴이 카메라 쪽(침대 앞쪽)을 봄. 사이드 포니테일은 캐릭터 왼쪽(머리 뒤)
$front = [HeroSleepMaker]::Make("$hero\idle_blink_south-east_0.png", "$hero\sleep.png", 56, 41.0, 55.5, $tilt, $false)
"sleep.png            턱 픽셀: $front"
# 좌우로 돌려 놓은 침대 (머리판이 화면 왼쪽 위): 그림을 그냥 뒤집으면 포니테일이 캐릭터 오른쪽으로 가니,
# 화면 왼쪽을 보는 남서 그림(턱 = (39, 55.5))을 반대로(반시계 63.43도) 돌린 그림을 따로 씀 → 포니테일은 그대로 캐릭터 왼쪽
$frontFlip = [HeroSleepMaker]::Make("$hero\idle_blink_south-west_0.png", "$hero\sleep_flip.png", 56, 39.0, 55.5, -$tilt, $false)
"sleep_flip.png       턱 픽셀: $frontFlip"
# 뒷모습: 북동 뒤통수 위 50줄 (머리카락만), 목 = (41, 53.5). 정수리를 (-2, 1) 로: 시계 방향 180 + 63.43도.
# 머리가 머리판 뒤에 누워서 머리판 위로 머리카락만 살짝 보입니다
$back = [HeroSleepMaker]::Make("$hero\idle_north-east_0.png", "$hero\sleep_back.png", 50, 41.0, 53.5, 180 + $tilt, $true)
"sleep_back.png       턱 픽셀: $back"
# 좌우로 돌린 뒷모습 침대: 북서 뒤통수 (목 = (38.5, 53.5)), 정수리를 (2, 1) 로: 시계 방향 180 - 63.43도
$backFlip = [HeroSleepMaker]::Make("$hero\idle_north-west_0.png", "$hero\sleep_back_flip.png", 50, 38.5, 53.5, 180 - $tilt, $true)
"sleep_back_flip.png  턱 픽셀: $backFlip"
if ($preview) {
  $art = Join-Path (Get-Location) 'Assets\Resources\Art'
  $P = { param($r) $r.Split(' ')[0..1] -replace ',', '' | % { [double]$_ } }
  $fp = & $P $front; $ffp = & $P $frontFlip; $bp = & $P $back; $bfp = & $P $backFlip
  [HeroSleepMaker]::Preview("$preview\sleep_front.png", @("$art\bed.png"), "$hero\sleep.png", $fp[0], $fp[1], $fx, $fy, $false, $false, @("$art\bed_blanket.png"))
  [HeroSleepMaker]::Preview("$preview\sleep_flip.png", @("$art\bed.png"), "$hero\sleep_flip.png", $ffp[0], $ffp[1], $fx, $fy, $true, $false, @("$art\bed_blanket.png"))
  [HeroSleepMaker]::Preview("$preview\sleep_back.png", @("$art\bed_back.png", "$art\bed_blanket_back.png"), "$hero\sleep_back.png", $bp[0], $bp[1], $bx, $by, $false, $false, @("$art\bed_headboard_back.png"))
  [HeroSleepMaker]::Preview("$preview\sleep_back_flip.png", @("$art\bed_back.png", "$art\bed_blanket_back.png"), "$hero\sleep_back_flip.png", $bfp[0], $bfp[1], $bx, $by, $true, $false, @("$art\bed_headboard_back.png"))
}
