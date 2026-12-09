# 침대에 누워 자는 주인공 머리(Hero/sleep.png, Hero/sleep_back.png)를 만듭니다. AI 생성 없이 픽셀을 돌립니다.
#  - 앞모습 침대: 눈 감은 숨쉬기 그림(idle_blink_south-east_0, 얼굴이 카메라 쪽)의 머리를 정수리가 침대 머리판 쪽(화면 오른쪽 위, 아이소 2:1 기울기)을
#    향하게 돌림 → 베개를 베고 누운 모습. 턱 아래(몸)는 볼록한 이불이 덮습니다.
#  - 좌우로 돌린 침대는 그림을 뒤집지 않고 반대 방향 그림(남서·북서)을 반대로 돌린 것을 씀 (사이드 포니테일이 늘 캐릭터 왼쪽)
#  - 뒷모습 침대 (머리판이 카메라 쪽): 앞모습과 같은 얼굴을 정수리가 카메라 쪽(화면 왼쪽 아래)을 향하게 돌림 (거꾸로 누운 얼굴)
# 돌릴 때는 도트가 깨지지 않게 RotSprite 방식: Scale2x 를 세 번(8배) 해서 매끈하게 키운 다음 돌리고, 가장 가까운 점으로 다시 줄입니다.
# 게임 코드(HeroSpriteSet)는 아래에 찍히는 턱 위치를 피벗으로 씁니다. 그림을 바꾸면 그 숫자(SleepPivot, SleepBackPivot)도 맞춥니다.
# 침대 그림 위에 얹어 본 미리보기: -preview 폴더 (-fx -fy / -bx -by: 턱이 놓일 침대 픽셀).
# 실행 (PowerShell): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\make_sleep.ps1)))
param([string]$preview = '', [double]$fx = 58.5, [double]$fy = 33.5, [double]$bx = 44, [double]$by = 41)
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
  /// tail (없으면 null): 사이드 포니테일을 머리와 같이 돌리지 않고 중력 쪽(화면 아래)으로 늘어뜨림.
  ///   { x0, y0, y1, kx, ky, straight, bendLen, lieY(%), refDx, refDy } — 원본에서 x >= x0, y0 <= y <= y1 인 머리카락·리본 픽셀(살색 빼고)이 꼬리.
  ///   (kx, ky) = 꼬리가 묶인 자리. 묶인 곳에서 straight 픽셀까지는 머리와 같이 돌리고, 그 뒤 bendLen 픽셀에 걸쳐 머리 각도 → 0 (똑바로 아래)으로 휘고,
  ///   휠수록 베개 위에 눕는 만큼 세로를 lieY% 로 줄임. tailRef 가 있으면 그 그림을 (refDx, refDy) 옮긴 자리와 색이 같은 픽셀만 꼬리.
  ///   꼬리는 머리 뒤 (돌린 머리가 비어 있는 곳에만).
  public static string Make(string src, string dst, int rows, double chinX, double chinY, double deg, bool hairOnly, int[] tail = null, string tailRef = null) {
    Color[,] s;
    bool[,] isTail;
    int w, h, fullH;
    Bitmap rb = tailRef != null ? new Bitmap(tailRef) : null;
    using (var b = new Bitmap(src)) {
      w = b.Width; fullH = b.Height; h = Math.Min(rows, b.Height);
      s = new Color[w, fullH];
      isTail = new bool[w, fullH];
      for (int y = 0; y < fullH; y++) for (int x = 0; x < w; x++) {
        var c = b.GetPixel(x, y);
        // hairOnly: 살색·귀 테두리는 빼고 머리카락(과 리본)만 — 머리판 위로 귀만 분홍 점처럼 튀어나오지 않게
        if (hairOnly && c.R > c.B + 10 && !(c.R - c.B > 50 && c.G > c.B && c.R < 0xF0)) c = Color.Transparent;
        s[x, y] = c;
        if (tail != null && c.A > 0 && x >= tail[0] && y >= tail[1] && y <= tail[2] && !Skin(c)) {
          bool ok = true;
          if (rb != null) {
            int rx = x - tail[8], ry = y - tail[9];
            ok = rx >= 0 && ry >= 0 && rx < rb.Width && ry < rb.Height && rb.GetPixel(rx, ry).ToArgb() == c.ToArgb();
          }
          isTail[x, y] = ok;
        }
      }
    }
    if (rb != null) rb.Dispose();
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

    // 꼬리: 8배 그림의 점마다 휜 자리(턱 기준)를 앞으로 계산
    var tailPts = new System.Collections.Generic.List<double[]>();
    if (tail != null) {
      double kx = tail[3], ky = tail[4], s0 = tail[5], L = tail[6], lie = tail[7] / 100.0;
      Func<double, double> Wt = t => { t -= s0; if (t <= 0) return 1; if (t >= L) return 0; double u = t / L; return 1 - u * u * (3 - 2 * u); };
      double kdx = kx - chinX, kdy = ky - chinY;
      double kox = kdx * cs - kdy * sn, koy = kdx * sn + kdy * cs;   // 묶인 자리 (돌린 뒤)
      const double st = 1.0 / K;
      for (int by = 0; by < fullH * K; by++)
        for (int bx = 0; bx < w * K; bx++) {
          int sx0 = bx / K, sy0 = by / K;
          if (!isTail[sx0, sy0]) continue;
          var c = big[bx, by]; if (c.A == 0) continue;
          double px = (bx + 0.5) / K, py = (by + 0.5) / K;
          double d = Math.Max(0, py - ky), e = px - kx;
          double X = 0, Y = 0;
          for (double t = 0; t < d; t += st) {
            double step = Math.Min(st, d - t), wt = Wt(t + step / 2), th = a * wt;
            X += -Math.Sin(th) * step;
            Y += Math.Cos(th) * step * (1 - (1 - lie) * (1 - wt));
          }
          double thd = a * Wt(d);
          double ox2 = kox + X + e * Math.Cos(thd), oy2 = koy + Y + e * Math.Sin(thd);
          tailPts.Add(new[] { ox2, oy2, c.ToArgb() });
          minX = Math.Min(minX, ox2); maxX = Math.Max(maxX, ox2); minY = Math.Min(minY, oy2); maxY = Math.Max(maxY, oy2);
        }
    }

    int ox = (int)Math.Floor(minX) - 1, oy = (int)Math.Floor(minY) - 1;
    int W = (int)Math.Ceiling(maxX) - ox + 2, H = (int)Math.Ceiling(maxY) - oy + 2;
    var o = new Bitmap(W, H, PixelFormat.Format32bppArgb);
    var filled = new bool[W, H];
    for (int y = 0; y < H; y++)
      for (int x = 0; x < W; x++) {
        // 새 그림의 픽셀 가운데 → 턱 기준 → 거꾸로 돌려서 원본(8배) 자리
        double dx = x + 0.5 + ox, dy = y + 0.5 + oy;
        double sx = dx * cs + dy * sn + chinX, sy = -dx * sn + dy * cs + chinY;
        int bx = (int)Math.Floor(sx * K), by = (int)Math.Floor(sy * K);
        if (bx < 0 || by < 0 || bx >= w * K || by >= h * K) continue;
        if (isTail[bx / K, by / K]) continue;
        var c = big[bx, by];
        if (c.A > 0) { o.SetPixel(x, y, c); filled[x, y] = true; }
      }
    // 꼬리: 픽셀 가운데에 가장 가까운 점의 색 (머리 뒤)
    var best = new double[W, H];
    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) best[x, y] = 1e9;
    var tc = new int[W, H];
    foreach (var p in tailPts) {
      int x = (int)Math.Floor(p[0] - ox), y = (int)Math.Floor(p[1] - oy);
      if (x < 0 || y < 0 || x >= W || y >= H || filled[x, y]) continue;
      double ddx = p[0] - ox - (x + 0.5), ddy = p[1] - oy - (y + 0.5), dd = ddx * ddx + ddy * ddy;
      if (dd < best[x, y]) { best[x, y] = dd; tc[x, y] = (int)p[2]; }
    }
    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
      if (best[x, y] < 0.02) o.SetPixel(x, y, Color.FromArgb(tc[x, y]));
    o.Save(dst, ImageFormat.Png);
    o.Dispose();
    return string.Format("{0:0.##}, {1:0.##} ({2}x{3})", -ox, -oy, W, H);
  }

  // 살색 (얼굴·귀): 분홍 계열. 리본(금색)은 G > B 라 빠짐
  static bool Skin(Color c) { return c.R > 0xD0 && c.G > 0x90 && c.B > 0xA0 && c.R > c.B; }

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
# (앞모습은 사이드 포니테일이 머리 아래(침대 앞쪽)로 가서 이불이 덮음)
$front = [HeroSleepMaker]::Make("$hero\idle_blink_south-east_0.png", "$hero\sleep.png", 56, 41.0, 55.5, $tilt, $false)
"sleep.png            턱 픽셀: $front"
# 좌우로 돌려 놓은 침대 (머리판이 화면 왼쪽 위): 그림을 그냥 뒤집으면 포니테일이 캐릭터 오른쪽으로 가니,
# 화면 왼쪽을 보는 남서 그림(턱 = (39, 55.5))을 반대로(반시계 63.43도) 돌린 그림을 따로 씀 → 포니테일은 그대로 캐릭터 왼쪽
# 사이드 포니테일이 머리 위쪽(침대 안쪽)에서 얼굴 옆으로 나오는데, 56줄에서 잘린 끝이 그대로 보이니
# 꼬리(남서 그림의 x >= 57, 25..78 줄, 묶인 곳 (63, 25))를 머리 가장자리(26픽셀)까지는 머리와 같이 돌리고
# 그 뒤 12픽셀에 걸쳐 화면 아래(중력)로 휘어 베개 위로 늘어뜨림 (눕는 만큼 세로 60%)
$frontFlip = [HeroSleepMaker]::Make("$hero\idle_blink_south-west_0.png", "$hero\sleep_flip.png", 56, 39.0, 55.5, -$tilt, $false, @(57, 25, 78, 63, 25, 26, 12, 60, 0, 0))
"sleep_flip.png       턱 픽셀: $frontFlip"
# 누워서 핸드폰 보는 얼굴: 눈 뜬 그림(idle_south-*_0)을 자는 그림보다 $phoneTurn 도 덜 눕혀 돌림
# → 얼굴이 침대 앞쪽(이불 밖으로 꺼낸 팔과 핸드폰 쪽)으로 돌아가 핸드폰을 바라보는 느낌. 턱 위치는 출력대로 (HeroSpriteSet.PhoneHeadPivot)
$phoneTurn = 20
$phone = [HeroSleepMaker]::Make("$hero\idle_south-east_0.png", "$hero\sleep_phone.png", 56, 41.0, 55.5, $tilt - $phoneTurn, $false)
"sleep_phone.png      턱 픽셀: $phone"
$phoneFlip = [HeroSleepMaker]::Make("$hero\idle_south-west_0.png", "$hero\sleep_phone_flip.png", 56, 39.0, 55.5, -($tilt - $phoneTurn), $false, @(57, 25, 78, 63, 25, 26, 12, 60, 0, 0))
"sleep_phone_flip.png 턱 픽셀: $phoneFlip"
# 뒷모습 (머리판이 카메라 쪽, 앞모습 발판 높이라 얼굴이 보임): 앞모습과 같은 눈 감은 얼굴을 정수리가 카메라 쪽(화면 왼쪽 아래 (-2, 1))을
# 향하게 시계 방향 180 + 63.43도 돌림 → 거꾸로 누운 얼굴. 턱 아래는 이불이 덮음
$back = [HeroSleepMaker]::Make("$hero\idle_blink_south-east_0.png", "$hero\sleep_back.png", 56, 41.0, 55.5, 180 + $tilt, $false)
"sleep_back.png       턱 픽셀: $back"
# 좌우로 돌린 뒷모습 침대는 sleep_back(_phone) 을 좌우로 뒤집어 씀: 남서 얼굴을 따로 돌리면 포니테일이 낮은 머리판 옆 틈으로 늘어짐
# 뒷모습 침대에서 핸드폰 보는 얼굴 (눈 뜸): 자는 얼굴과 같은 각도 (덜 눕히면 머리가 낮은 머리판 옆 틈으로 삐져나옴)
$phoneBack = [HeroSleepMaker]::Make("$hero\idle_south-east_0.png", "$hero\sleep_phone_back.png", 56, 41.0, 55.5, 180 + $tilt, $false)
"sleep_phone_back.png 턱 픽셀: $phoneBack"
if ($preview) {
  $art = Join-Path (Get-Location) 'Assets\Resources\Art'
  $P = { param($r) $r.Split(' ')[0..1] -replace ',', '' | % { [double]$_ } }
  $fp = & $P $front; $ffp = & $P $frontFlip; $bp = & $P $back
  [HeroSleepMaker]::Preview("$preview\sleep_front.png", @("$art\bed.png"), "$hero\sleep.png", $fp[0], $fp[1], $fx, $fy, $false, $false, @("$art\bed_blanket.png"))
  [HeroSleepMaker]::Preview("$preview\sleep_flip.png", @("$art\bed.png"), "$hero\sleep_flip.png", $ffp[0], $ffp[1], $fx, $fy, $true, $false, @("$art\bed_blanket.png"))
  [HeroSleepMaker]::Preview("$preview\sleep_back.png", @("$art\bed_back.png"), "$hero\sleep_back.png", $bp[0], $bp[1], $bx, $by, $false, $false, @("$art\bed_blanket_back.png", "$art\bed_headboard_back.png"))
  [HeroSleepMaker]::Preview("$preview\sleep_back_flip.png", @("$art\bed_back.png"), "$hero\sleep_back.png", $bp[0], $bp[1], $bx, $by, $true, $true, @("$art\bed_blanket_back.png", "$art\bed_headboard_back.png"))
}
