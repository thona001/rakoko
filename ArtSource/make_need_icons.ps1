# 배고픔·목마름 게이지 그림 (Art/UI/need_stomach*.png, need_drop*.png) 을 만듭니다. AI 생성 없이 도형으로 픽셀을 찍습니다.
#  - need_X.png      : 빈 그릇 (밝은 바깥 테두리 + 진한 색 테두리 + 비어 있는 속은 크림색 홈)
#  - need_X_fill.png : 속만 색으로 가득 채운 그림. 게임은 이 그림을 아래에서부터 게이지만큼만 보여 줘서 '얼마나 찼는지' 를 나타냅니다
#  위장 = 주황 계열 (위에서 식도가 들어와 왼쪽 아래로 불룩한 주머니, 오른쪽 끝은 아래로 꺾이는 관), 물방울 = 파랑 계열.
# 그림 스타일은 다른 UI 아이콘(icon_heart 등)과 같게: 바깥 1px 크림 테두리, 안쪽 1px 진한 테두리, 왼쪽 위 하이라이트.
# 실행 (PowerShell): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\make_need_icons.ps1)))
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
public static class NeedIconMaker {
  static Color C(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }

  // 점에서 선분까지 거리
  static double Seg(double px, double py, double ax, double ay, double bx, double by) {
    double dx = bx - ax, dy = by - ay, t = ((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy);
    t = Math.Max(0, Math.Min(1, t));
    double ex = px - (ax + dx * t), ey = py - (ay + dy * t);
    return Math.Sqrt(ex * ex + ey * ey);
  }

  static bool Ell(double x, double y, double cx, double cy, double rx, double ry) {
    double u = (x - cx) / rx, v = (y - cy) / ry; return u * u + v * v <= 1;
  }

  // 위장 (J 모양 강낭콩): 위에서 식도가 들어와, 왼쪽 위의 불룩한 윗부분 → 아래로 휘어 → 오른쪽으로 뭉툭한 끝(유문).
  // 가운데 선을 따라 굵기가 줄어드는 관으로 그림 (안쪽 오목한 곳 = 작은 굽이)
  // 끝은 뾰족하게 위로 올리지 않고 (고추처럼 보임) 뭉툭하게 옆으로 나와 아래로 꺾이는 짧은 관(십이지장)으로
  static readonly double[,] Bean = { { 6.0, 7.0, 5.6 }, { 6.3, 11.5, 6.0 }, { 9.2, 15.2, 5.4 }, { 13.6, 16.4, 4.2 }, { 17.0, 15.6, 3.0 } };
  static bool Stomach(double x, double y) {
    if (Seg(x, y, 12.6, -1.0, 10.8, 4.5) <= 1.9) return true;   // 식도
    if (Seg(x, y, 17.0, 15.6, 19.4, 16.0) <= 2.0) return true;  // 유문 (옆으로)
    if (Seg(x, y, 19.4, 16.0, 19.6, 21.5) <= 1.7) return true;  // 십이지장 (아래로 꺾임)
    for (int i = 0; i + 1 < Bean.GetLength(0); i++) {
      double ax = Bean[i, 0], ay = Bean[i, 1], bx = Bean[i + 1, 0], by = Bean[i + 1, 1];
      double dx = bx - ax, dy = by - ay, t = ((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy);
      t = Math.Max(0, Math.Min(1, t));
      double ex = x - (ax + dx * t), ey = y - (ay + dy * t);
      double r = Bean[i, 2] + (Bean[i + 1, 2] - Bean[i, 2]) * t;
      if (ex * ex + ey * ey <= r * r) return true;
    }
    return false;
  }

  // 물방울: 위가 뾰족, 아래가 동그란 방울
  static bool Drop(double x, double y) {
    double cx = 9.0, cy = 15.0, r = 7.0, tip = 1.0;
    if (Ell(x, y, cx, cy, r, r)) return true;
    if (y < tip || y > cy) return false;
    double t = (y - tip) / (cy - tip);              // 0 (끝) → 1 (원 가운데 높이)
    double half = r * Math.Pow(t, 0.75);
    return Math.Abs(x - cx) <= half;
  }

  /// shape: "stomach" | "drop". 빈 그림과 채운 그림을 같은 크기로 저장. 속 영역 (위 줄, 아래 줄) 을 돌려줌.
  public static string Make(string shape, int W, int H, string emptyPath, string fillPath,
                            int dark, int baseC, int light, int shade) {
    Func<double, double, bool> inside = shape == "stomach" ? (Func<double, double, bool>)Stomach : Drop;
    // 픽셀 가운데로 판단 (그림 좌표는 바깥 테두리 1px 를 위해 +1 옮김)
    var body = new bool[W, H];
    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) body[x, y] = inside(x - 1 + 0.5, y - 1 + 0.5);
    Func<bool[,], int, int, bool> At = (m, x, y) => x >= 0 && y >= 0 && x < W && y < H && m[x, y];
    var outline = new bool[W, H];   // 몸의 가장자리 = 진한 테두리
    var inner = new bool[W, H];     // 그 안 = 속
    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
      if (!body[x, y]) continue;
      bool edge = !At(body, x - 1, y) || !At(body, x + 1, y) || !At(body, x, y - 1) || !At(body, x, y + 1);
      if (edge) outline[x, y] = true; else inner[x, y] = true;
    }
    var empty = new Bitmap(W, H, PixelFormat.Format32bppArgb);
    var fill = new Bitmap(W, H, PixelFormat.Format32bppArgb);
    int top = H, bottom = -1;
    Color cream = C(0xFFFFF7), hole = C(0xE7E1CF), holeShade = C(0xD6D0BF);
    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
      if (outline[x, y]) { empty.SetPixel(x, y, C(dark)); continue; }
      if (inner[x, y]) {
        top = Math.Min(top, y); bottom = Math.Max(bottom, y);
        // 빈 속: 크림 홈, 위쪽(테두리 바로 아래) 한 줄은 그늘
        empty.SetPixel(x, y, At(inner, x, y - 1) ? hole : holeShade);
        // 채운 속: 왼쪽 위 가장자리는 밝게, 오른쪽 아래 가장자리는 어둡게
        Color c = C(baseC);
        if (!At(inner, x - 1, y) || !At(inner, x - 1, y - 1)) c = C(light);
        else if (!At(inner, x + 1, y) || !At(inner, x, y + 1)) c = C(shade);
        fill.SetPixel(x, y, c);
        continue;
      }
      // 몸 바깥 1px = 크림 테두리 (다른 아이콘처럼 배경에서 떠 보이게)
      bool near = At(body, x - 1, y) || At(body, x + 1, y) || At(body, x, y - 1) || At(body, x, y + 1);
      if (near) empty.SetPixel(x, y, cream);
    }
    // 반짝임: 속의 왼쪽 위에서 조금 안쪽에 흰 점 2개 (채운 그림)
    for (int y = top; y <= bottom; y++) {
      int x0 = -1; for (int x = 0; x < W; x++) if (inner[x, y]) { x0 = x; break; }
      if (x0 < 0) continue;
      int gy = shape == "drop" ? top + (bottom - top) * 6 / 10 : top + (bottom - top) * 4 / 10;
      if (y == gy || y == gy + 1) { int gx = x0 + 2; if (At(inner, gx, y)) fill.SetPixel(gx, y, C(0xFFFFF7)); }
    }
    empty.Save(emptyPath, ImageFormat.Png); fill.Save(fillPath, ImageFormat.Png);
    empty.Dispose(); fill.Dispose();
    return string.Format("{0}: {1}x{2}, inner rows {3}..{4}", shape, W, H, top, bottom);
  }
}
'@
$ui = Join-Path (Get-Location) 'Assets\Resources\Art\UI'
#                        모양       가로 세로  빈 그림                       채운 그림                         진한 테두리  기본      밝게      어둡게
[NeedIconMaker]::Make('stomach', 23, 25, "$ui\need_stomach.png", "$ui\need_stomach_fill.png", 0x9A5B2E, 0xF2A05C, 0xF8C690, 0xD9803E)
[NeedIconMaker]::Make('drop',    20, 25, "$ui\need_drop.png",    "$ui\need_drop_fill.png",    0x3D6E9E, 0x6FB4E8, 0xB5DDF7, 0x4E8FC8)
