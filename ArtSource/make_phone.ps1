# 라코코의 핸드폰 그림을 만듭니다. AI 생성 없이 도형으로 픽셀을 찍습니다 (주인공 도트 = 64 PPU).
#  - Hero/phone.png          : 손에 든 핸드폰 (카메라 쪽에서 보이는 뒷면: 연보라 케이스 + 카메라)
#  - Hero/bed_phone*.png     : 침대에 누워 이불 밖으로 한쪽 팔을 꺼내 핸드폰을 든 팔 (이불 위에 덧그림)
#      bed_phone.png / bed_phone_flip.png       : 앞모습 침대 / 좌우로 돌린 앞모습 침대 (피벗 = 누운 머리의 턱)
#      bed_phone_back.png / bed_phone_back_flip.png : 뒷모습 침대 (피벗 = 누운 머리의 목)
#    팔: 소매(셔츠) 끝이 이불 가장자리에서 나오고, 아래팔이 위로 서서 손에 핸드폰.
# 게임 코드(HeroSpriteSet.BedPhone)는 각 그림의 피벗(아래 출력)을 씁니다.
# 침대 위에 얹어 본 미리보기: -preview 폴더
# 실행 (PowerShell): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\make_phone.ps1)))
param([string]$preview = '')
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
public static class PhoneArt {
  static Color C(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }
  // 주인공 그림에서 뽑은 색
  static readonly Color Skin = C(0xF5D8E6), SkinShade = C(0xF0BCD0), SkinLine = C(0x7F2636);
  static readonly Color Sleeve = C(0xD8DEF6), SleeveShade = C(0x9CA7DA), SleeveLine = C(0x2A2E4A);
  static readonly Color Case = C(0xC9B6F2), CaseLight = C(0xE4DAFA), CaseShade = C(0xA893D9), CaseLine = C(0x2A263A);

  static double Seg(double px, double py, double ax, double ay, double bx, double by) {
    double dx = bx - ax, dy = by - ay, t = ((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy);
    t = Math.Max(0, Math.Min(1, t));
    double ex = px - (ax + dx * t), ey = py - (ay + dy * t);
    return Math.Sqrt(ex * ex + ey * ey);
  }

  /// 굵은 선(캡슐)을 칠함: 테두리 1px + 속 (선의 왼쪽 = 밝게, 오른쪽 = 그늘)
  static void Capsule(Color?[,] o, double ax, double ay, double bx, double by, double r, Color fill, Color shade, Color line) {
    int W = o.GetLength(0), H = o.GetLength(1);
    double nx = -(by - ay), ny = bx - ax, nl = Math.Sqrt(nx * nx + ny * ny); nx /= nl; ny /= nl;
    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
      double px = x + 0.5, py = y + 0.5, d = Seg(px, py, ax, ay, bx, by);
      if (d > r) continue;
      if (d > r - 1.0) { o[x, y] = line; continue; }
      double side = (px - ax) * nx + (py - ay) * ny;
      o[x, y] = side > r * 0.5 ? shade : fill;
    }
  }

  /// 핸드폰 (뒷면): (x0, y0) 왼쪽 위, w x h
  static void Phone(Color?[,] o, int x0, int y0, int w, int h) {
    for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
      bool edge = x == 0 || y == 0 || x == w - 1 || y == h - 1;
      bool corner = (x == 0 || x == w - 1) && (y == 0 || y == h - 1);
      if (corner) continue;
      Color c = edge ? CaseLine : x == 1 ? CaseLight : (x == w - 2 || y == h - 2) ? CaseShade : Case;
      o[x0 + x, y0 + y] = c;
    }
    o[x0 + 2, y0 + 2] = CaseLine;           // 카메라
    o[x0 + 3, y0 + 2] = CaseShade;
    o[x0 + w / 2, y0 + h / 2 + 1] = C(0xF4B6C8); // 케이스의 분홍 하트 점
  }

  static void Save(Color?[,] o, string path, bool mirror) {
    int W = o.GetLength(0), H = o.GetLength(1);
    using (var b = new Bitmap(W, H, PixelFormat.Format32bppArgb)) {
      for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        if (o[x, y].HasValue) b.SetPixel(mirror ? W - 1 - x : x, y, o[x, y].Value);
      b.Save(path, ImageFormat.Png);
    }
  }

  public static void HandPhone(string path) {
    var o = new Color?[7, 10];
    Phone(o, 0, 0, 7, 10);
    Save(o, path, false);
  }

  /// 침대에서 든 팔 + 핸드폰. 그림 크기 W x H, 턱(피벗) = (cx, cy) (왼쪽 위 기준 픽셀).
  /// (ex, ey) = 이불에서 팔이 나오는 곳 (팔꿈치), (hx, hy) = 손. 핸드폰은 손 위에.
  public static string BedArm(string path, bool mirror, int W, int H, int cx, int cy, double ex, double ey, double hx, double hy, bool tuck = false) {
    var o = new Color?[W, H];
    ex += cx; ey += cy; hx += cx; hy += cy;
    // 아래팔 (팔꿈치 → 손)
    Capsule(o, ex, ey, hx, hy, 3.1, Skin, SkinShade, SkinLine);
    // 소매: 이불에서 나온 셔츠 끝 (팔꿈치 쪽 짧게)
    double dx = hx - ex, dy = hy - ey, l = Math.Sqrt(dx * dx + dy * dy);
    Capsule(o, ex - dx / l * 0.5, ey - dy / l * 0.5, ex + dx / l * 3.5, ey + dy / l * 3.5, 3.4, Sleeve, SleeveShade, SleeveLine);
    if (tuck)
      for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
        if (y - ey > (x - ex) * 0.5) o[x, y] = null;
    // 핸드폰: 손 위쪽, 손가락이 아래 모서리를 잡음
    int pw = 9, ph = 13, px0 = (int)Math.Round(hx - pw / 2.0), py0 = (int)Math.Round(hy - ph + 3);
    Phone(o, px0, py0, pw, ph);
    // 엄지·손가락 끝 (핸드폰 양옆 아래)
    o[px0, py0 + ph - 3] = Skin; o[px0 - 1, py0 + ph - 3] = SkinLine;
    o[px0 + pw - 1, py0 + ph - 4] = Skin; o[px0 + pw, py0 + ph - 4] = SkinLine;
    Save(o, path, mirror);
    int pcx = mirror ? W - cx : cx;
    return string.Format("{0}: {1}x{2}, pivot (top-left) {3}, {4}", System.IO.Path.GetFileName(path), W, H, pcx, cy);
  }

  /// 미리보기: 침대(방 도트 2배) + 머리 + 이불 + 팔을 겹침
  public static void Preview(string outp, string[] below, string head, double hpx, double hpy, string arm, double apx, double apy, double atX, double atY, bool flip, string[] above, bool armUnderAbove) {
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
    double ax = atX * 2, ay = atY * 2;
    if (flip) ax = W - ax;
    Action<string, double, double> Hero = (p, pvx, pvy) => {
      using (var hb = new Bitmap(p))
        for (int y = 0; y < hb.Height; y++) for (int x = 0; x < hb.Width; x++) {
          var c = hb.GetPixel(x, y); if (c.A == 0) continue;
          int X = (int)Math.Floor(ax + (x + 0.5 - pvx)), Y = (int)Math.Floor(ay + (y + 0.5 - pvy));
          if (X >= 0 && Y >= 0 && X < W && Y < H) o.SetPixel(X, Y, c);
        }
    };
    foreach (var p in below) Room(p);
    Hero(head, hpx, hpy);
    if (armUnderAbove) Hero(arm, apx, apy);
    foreach (var p in above) Room(p);
    if (!armUnderAbove) Hero(arm, apx, apy);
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
$art = Join-Path (Get-Location) 'Assets\Resources\Art'
[PhoneArt]::HandPhone("$hero\phone.png")

# 앞모습 침대: 얼굴은 카메라 쪽(침대 앞쪽)을 봄. 이불 속에서 위팔을 침대 앞쪽으로 뻗어 팔꿈치를 대고
# (Bed.ArmShoulder → ArmElbow: 그 자리 이불이 살짝 들림), 들린 이불 꼭대기에서 아래팔이 나와 얼굴 옆 앞에 핸드폰.
# 돌린 침대(flip)는 좌우 거울 (얼굴 옆 = 화면 왼쪽). 침대 앞쪽 = 뒤집지 않은 침대에선 화면 오른쪽
#                              파일                    뒤집기  가로 세로 턱x 턱y   팔꿈치(턱 기준)  손(턱 기준)
$f  = [PhoneArt]::BedArm("$hero\bed_phone.png",      $false, 48, 30,  8, 10,  20, 12,          31,  4)
$ff = [PhoneArt]::BedArm("$hero\bed_phone_flip.png", $true,  48, 30,  8, 10,  20, 12,          31,  4)
# 뒷모습 침대: 머리는 머리판 뒤(카메라 쪽), 몸은 목에서 화면 오른쪽 위로. 목 옆 이불 끝에서 팔이 나와 머리 위로 핸드폰
$b  = [PhoneArt]::BedArm("$hero\bed_phone_back.png",      $false, 40, 44, 20, 32, 13, -9,  4, -20, $true)
$bf = [PhoneArt]::BedArm("$hero\bed_phone_back_flip.png", $true,  40, 44, 20, 32, 13, -9,  4, -20, $true)
$f; $ff; $b; $bf

if ($preview) {
  $P = { param($r) ($r -split 'pivot \(top-left\) ')[1] -split ', ' | % { [double]$_ } }
  $fp = & $P $f; $ffp = & $P $ff; $bp = & $P $b; $bfp = & $P $bf
  # 턱이 놓이는 침대 픽셀 = WorldBuilder.BedPillowPx (52.5, 35.7) / BedBackHeadPx (40, 42)
  [PhoneArt]::Preview("$preview\phone_front.png", @("$art\bed.png"), "$hero\sleep_phone.png", 32, 70, "$hero\bed_phone.png", $fp[0], $fp[1], 52.5, 35.7, $false, @("$art\bed_blanket.png"), $false)
  [PhoneArt]::Preview("$preview\phone_flip.png", @("$art\bed.png"), "$hero\sleep_phone_flip.png", 68, 70, "$hero\bed_phone_flip.png", $ffp[0], $ffp[1], 52.5, 35.7, $true, @("$art\bed_blanket.png"), $false)
  [PhoneArt]::Preview("$preview\phone_back.png", @("$art\bed_back.png", "$art\bed_blanket_back.png"), "$hero\sleep_back.png", 67, 35, "$hero\bed_phone_back.png", $bp[0], $bp[1], 40, 42, $false, @("$art\bed_headboard_back.png"), $true)
  [PhoneArt]::Preview("$preview\phone_back_flip.png", @("$art\bed_back.png", "$art\bed_blanket_back.png"), "$hero\sleep_back_flip.png", 17, 34, "$hero\bed_phone_back_flip.png", $bfp[0], $bfp[1], 40, 42, $true, @("$art\bed_headboard_back.png"), $true)
}


