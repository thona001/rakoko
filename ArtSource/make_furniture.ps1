# 방 가구를 직접 그립니다 (AI 생성 없음). Sprout Lands 느낌: 큼직한 상자 모양, 파스텔, 같은 계열의 진한 색 테두리.
# 모든 가구는 방과 같은 2:1 아이소메트릭 격자 위에 상자(box)와 둥근 덩어리(blob)를 쌓아 만듭니다.
#   좌표: u = 칸 c 방향(화면 오른쪽 아래), v = 칸 r 방향(화면 왼쪽 아래), h = 높이. 한 칸 = 16.
#   가구가 차지하는 바닥이 정확히 u 0..U, v 0..V 라서 벽(u = 0 또는 v = 0 쪽)을 뚫고 들어가지 않습니다.
#   그림 크기 = (U+V+16) x ((U+V)/2 + Hmax + 16), 바닥 앞쪽 꼭짓점이 왼쪽 아래 기준 (8+U, 8) 픽셀 → WorldBuilder 의 피벗.
# 실행 (PowerShell): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\make_furniture.ps1)))
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;

public class IsoFurn {
  // ── Sprout Lands 기본 팔레트 (8색씩 12계열, 어두운 → 밝은) ──
  static readonly string[] Pal = (
    "713970,8A4A70,A35B70,AF6776,BD757E,D99A9A,E8B5AC,F3D8C5," +
    "6B4B5B,865161,A16159,BA7C54,D79E61,EEBA77,F2CF8C,F7EBAA," +
    "795E53,957A4B,B09643,BFA954,D4C169,EAE178,EEEE9B,F3F2C0," +
    "566560,67835C,78A158,8DB15D,A4C263,C0D470,D2E077,E8EEAA," +
    "505E77,5F7A79,6E967C,82A884,97BB8E,AED499,C2E09A,DFF0BB," +
    "4A588E,577297,658CA1,7BA6B4,8CBFC2,9BD4C3,B1E0BE,D6F1CD," +
    "4C468B,555793,5F699C,7180B1,8599C7,92B2D4,99C5DE,CBE0DE," +
    "504086,5C4E92,685D9E,766DAA,867FB8,A09DD4,BCAFDE,DDD5DE," +
    "583F83,694A87,7B568C,90689F,A77BB3,C89DD1,D8B1E0,EBD6E0," +
    "754C60,90625D,AA7959,B68962,C49A6C,DCB98A,E8CFA6,F3E5C2," +
    "645552,7B6762,8C7369,9D866F,B2A486,C4BC93,DED9AB,F0EFB9," +
    "353738,474A4B,545959,6B7470,818B83,9DA89A,C1C8B9,DCE0D2").Split(',');
  public static Color P(int ramp, int i) { int rgb = Convert.ToInt32(Pal[ramp * 8 + Math.Max(0, Math.Min(7, i))], 16); return Color.FromArgb(255, rgb >> 16, (rgb >> 8) & 255, rgb & 255); }
  // 계열 번호
  public const int PINK = 0, ORANGE = 1, YELLOW = 2, GREEN = 3, SAGE = 4, TEAL = 5, BLUE = 6, INDIGO = 7, PURPLE = 8, WOOD = 9, KHAKI = 10, GREY = 11;

  static Dictionary<int, int[]> _index;
  static int[] Find(Color c) {
    if (_index == null) { _index = new Dictionary<int, int[]>(); for (int r = 0; r < 12; r++) for (int i = 0; i < 8; i++) _index[P(r, i).ToArgb()] = new[] { r, i }; }
    int[] ri; return _index.TryGetValue(c.ToArgb(), out ri) ? ri : null;
  }
  // 테두리: 나무·주황은 가장 진한 색, 나머지는 같은 계열에서 4단계 진한 색
  static Color Outline(Color c) { var ri = Find(c); if (ri == null) return P(WOOD, 0); return (ri[0] == WOOD || ri[0] == ORANGE) ? P(ri[0], 0) : P(ri[0], ri[1] - 4); }
  static Color Lighter(Color c) { var ri = Find(c); return ri == null ? c : P(ri[0], ri[1] + 1); }

  // ── 그림판 ──
  public readonly int U, V, Hmax, W, H;
  const int M = 8;
  readonly Color[,] px; readonly bool[,] on;
  public IsoFurn(int U, int V, int Hmax) {
    this.U = U; this.V = V; this.Hmax = Hmax;
    W = U + V + 2 * M; H = (U + V) / 2 + Hmax + 2 * M;
    px = new Color[W, H]; on = new bool[W, H];
  }
  public double X(double u, double v) { return M + V + (u - v); }
  public double Y(double u, double v, double h) { return M + Hmax + (u + v) / 2.0 - h; }

  // 한 덩어리(상자 하나, 둥근 덩어리 하나)를 임시 층에 그린 뒤, 가장자리를 진한 색으로 두르고 그림판에 얹습니다
  Color[,] lc; int[,] lf;
  void BeginLayer() { lc = new Color[W, H]; lf = new int[W, H]; for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) lf[x, y] = -1; }
  void Plot(double x, double y, Color c, int face) {
    int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y);
    if (ix < 0 || iy < 0 || ix >= W || iy >= H) return;
    lc[ix, iy] = c; lf[ix, iy] = face;
  }
  void EndLayer(bool outline) {
    for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) {
      if (lf[x, y] < 0) continue;
      Color c = lc[x, y];
      bool edge = x == 0 || y == 0 || x == W - 1 || y == H - 1 || lf[x - 1, y] < 0 || lf[x + 1, y] < 0 || lf[x, y - 1] < 0 || lf[x, y + 1] < 0;
      if (outline && edge) c = Outline(lc[x, y]);
      else if (lf[x, y] == 0 && y + 1 < H && lf[x, y + 1] > 0) c = Lighter(c);   // 윗면 앞 가장자리 밝게
      px[x, y] = c; on[x, y] = true;
    }
  }

  public delegate Color? Detail(int face, double a, double b);

  /// 상자: 윗면 top, 왼쪽 앞면(v = v1, 화면 왼쪽 아래를 봄) left, 오른쪽 앞면(u = u1) right
  public void Box(double u0, double u1, double v0, double v1, double h0, double h1, Color top, Color left, Color right, Detail d = null, bool outline = true) {
    BeginLayer();
    const double s = 0.25;
    for (double a = u0; a <= u1 + 1e-9; a += s) for (double h = h0; h <= h1 + 1e-9; h += s) {
      Color c = left; if (d != null) { var o = d(1, a - u0, h - h0); if (o.HasValue) c = o.Value; }
      Plot(X(a, v1), Y(a, v1, h), c, 1);
    }
    for (double b = v0; b <= v1 + 1e-9; b += s) for (double h = h0; h <= h1 + 1e-9; h += s) {
      Color c = right; if (d != null) { var o = d(2, b - v0, h - h0); if (o.HasValue) c = o.Value; }
      Plot(X(u1, b), Y(u1, b, h), c, 2);
    }
    for (double a = u0; a <= u1 + 1e-9; a += s) for (double b = v0; b <= v1 + 1e-9; b += s) {
      Color c = top; if (d != null) { var o = d(0, a - u0, b - v0); if (o.HasValue) c = o.Value; }
      Plot(X(a, b), Y(a, b, h1), c, 0);
    }
    EndLayer(outline);
  }
  public void Box(double u0, double u1, double v0, double v1, double h0, double h1, int ramp, int shade, Detail d = null) {
    Box(u0, u1, v0, v1, h0, h1, P(ramp, shade), P(ramp, shade - 1), P(ramp, shade - 2), d);
  }

  /// 둥근 덩어리 (잎, 갓): (u, v, h) 를 가운데로 화면에서 rx x ry 타원. 아래쪽은 어둡게, 왼쪽 위에 반짝임
  public void Blob(double u, double v, double h, double rx, double ry, int ramp, int shade, bool flatBottom = false) {
    BeginLayer();
    double cx = X(u, v), cy = Y(u, v, h);
    for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) {
      double dx = (x + 0.5 - cx) / rx, dy = (y + 0.5 - cy) / ry;
      if (dx * dx + dy * dy > 1.0) continue;
      if (flatBottom && dy > 0.35) continue;
      int sh = shade;
      if (dy > 0.25 || dx > 0.55) sh = shade - 1;
      if ((dx + 0.35) * (dx + 0.35) + (dy + 0.45) * (dy + 0.45) < 0.08) sh = shade + 1;
      lc[x, y] = P(ramp, sh); lf[x, y] = 0;
    }
    EndLayer(true);
  }

  /// 점 하나 (테두리 없음)
  public void Dot(double u, double v, double h, Color c) { int x = (int)Math.Floor(X(u, v)), y = (int)Math.Floor(Y(u, v, h)); if (x >= 0 && y >= 0 && x < W && y < H) { px[x, y] = c; on[x, y] = true; } }

  public void Save(string path) {
    var bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb);
    for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) if (on[x, y]) bmp.SetPixel(x, y, px[x, y]);
    bmp.Save(path, ImageFormat.Png); bmp.Dispose();
  }

  // ───────────────────────── 가구 ─────────────────────────
  static Color Wd(int i) { return P(WOOD, i - 1); }   // 나무색 (한 단계 진하게 써서 꿀색 원목 느낌)

  // 침대: 바닥 2칸(u) x 3칸(v), 머리판이 v = 0 (오른쪽 뒷벽) 쪽. blanketOnly 면 잘 때 머리 위에 덮을 이불 + 발판만
  public static int[] Bed(string path, bool blanketOnly) {
    var f = new IsoFurn(32, 48, 26);
    Detail panel = (face, a, b) => (face == 1 && a > 4 && a < 28 && b > 6 && b < 20) ? (Color?)(((int)a == 5 || (int)a == 27 || (int)b == 7 || (int)b == 19) ? Wd(3) : Wd(5)) : null;
    if (!blanketOnly) {
      f.Box(0, 32, 0, 4, 0, 26, Wd(6), Wd(5), Wd(4), panel);                    // 머리판
      f.Box(0, 32, 4, 45, 0, 9, Wd(5), Wd(4), Wd(3));                            // 틀
      f.Box(1, 31, 4, 44, 9, 13, P(KHAKI, 7), P(KHAKI, 6), P(KHAKI, 5));         // 매트리스
      f.Box(6, 26, 6, 15, 13, 17, P(WOOD, 7), P(WOOD, 6), P(WOOD, 5),            // 크림색 베개
        (face, a, b) => face == 0 && (a < 1.5 || a > 18.5 || b < 1.5 || b > 7.5) ? (Color?)P(WOOD, 6) : null);
    }
    // 이불: 접힌 윗단은 밝은 분홍, 바느질 점 무늬
    f.Box(0.5, 31.5, 18, 45, 9, 14.5, P(PINK, 6), P(PINK, 5), P(PINK, 4), (face, a, b) => {
      if (face == 0 && b < 5) return (Color?)(b < 4.2 ? P(PINK, 7) : P(PINK, 5));
      if (face == 0 && ((int)Math.Floor(a) % 6 == 3) && ((int)Math.Floor(b) % 6 == 2)) return P(PINK, 7);
      if (face == 1 && b > 4 && ((int)Math.Floor(a) % 6 == 3)) return P(PINK, 6);
      return null;
    });
    f.Box(0, 32, 45, 48, 0, 16, Wd(6), Wd(5), Wd(4), (face, a, b) => (face == 1 && a > 4 && a < 28 && b > 4 && b < 12) ? (Color?)(((int)a == 5 || (int)a == 27 || (int)b == 5 || (int)b == 11) ? Wd(3) : Wd(5)) : null); // 발판
    f.Save(path);
    // 잘 때 턱이 놓일 곳: 이불 윗단 가운데 (u 18, v 18, h 14.5) → 왼쪽 위 기준 픽셀
    return new[] { (int)Math.Round(f.X(18, 18)), (int)Math.Round(f.Y(18, 18, 14.5)) };
  }

  // 컴퓨터 책상: 바닥 2칸(u) x 1칸(v), 뒤(v = 0)가 오른쪽 뒷벽. 앞(v+)에 의자가 옴
  public static void Desk(string path) {
    var f = new IsoFurn(32, 16, 36);
    f.Box(1, 4, 1, 4, 0, 17, 9, 5); f.Box(28, 31, 1, 4, 0, 17, 9, 4);           // 뒷다리
    f.Box(19, 31, 1, 15, 4, 17, Wd(5), Wd(4), Wd(3), (face, a, b) =>           // 서랍장
      face == 1 && ((int)b == 6 || (int)b == 11) ? (Color?)Wd(2) : (face == 1 && (int)a == 6 && ((int)b == 8 || (int)b == 13)) ? (Color?)P(YELLOW, 6) : null);
    f.Box(1, 4, 12, 15, 0, 17, 9, 5);                                            // 앞다리
    f.Box(0, 32, 0, 16, 17, 20, Wd(6), Wd(5), Wd(4));                            // 상판
    f.Box(4, 20, 1, 9, 20, 22, P(KHAKI, 6), P(KHAKI, 5), P(KHAKI, 4));           // 모니터 받침
    f.Box(5, 19, 2, 9, 22, 34, P(KHAKI, 7), P(KHAKI, 6), P(KHAKI, 5), (face, a, b) => {  // 레트로 모니터, 화면은 앞(왼쪽 앞면)
      if (face != 1) return null;
      if (a < 2 || a > 12 || b < 2.5 || b > 10.5) return null;
      if (a < 2.6 || a > 11.4 || b < 3.1 || b > 9.9) return P(BLUE, 3);
      return (a + (10 - b)) % 7 < 1.2 ? P(BLUE, 7) : P(BLUE, 6);
    });
    f.Box(4, 20, 11, 15, 20, 21, P(KHAKI, 7), P(KHAKI, 6), P(KHAKI, 5),           // 키보드
      (face, a, b) => face == 0 && ((int)a % 2 == 1) && ((int)b % 2 == 1) ? (Color?)P(KHAKI, 5) : null);
    f.Box(24, 29, 4, 9, 20, 25, P(ORANGE, 5), P(ORANGE, 4), P(ORANGE, 3),         // 작은 화분
      (face, a, b) => face == 0 ? (Color?)P(ORANGE, 0) : null);
    f.Blob(26.5, 6.5, 28, 4.5, 3.5, GREEN, 5);
    f.Save(path);
  }

  // 의자: 1칸, 앉는 사람은 v- 쪽(책상)을 봄 → 등받이가 v+ 쪽(방 쪽)
  public static void Chair(string path) {
    var f = new IsoFurn(16, 16, 26);
    f.Box(3, 5, 3, 5, 0, 9, 9, 5); f.Box(11, 13, 3, 5, 0, 9, 9, 4);             // 뒤쪽(책상 쪽) 다리
    f.Box(11, 13, 11, 13, 0, 9, 9, 4);
    f.Box(3, 13, 3, 13, 9, 11, Wd(6), Wd(5), Wd(4));                             // 앉는 판
    f.Box(3.5, 12.5, 3.5, 11, 11, 12.5, P(TEAL, 6), P(TEAL, 5), P(TEAL, 4));     // 민트 방석
    f.Box(3, 5, 11, 13, 0, 9, 9, 5);                                             // 앞다리
    f.Box(3, 5, 11, 13, 11, 25, 9, 5); f.Box(11, 13, 11, 13, 11, 25, 9, 4);     // 등받이 기둥
    f.Box(4, 12, 11.5, 12.5, 15, 17, 9, 5); f.Box(3, 13, 11, 13, 20, 25, Wd(6), Wd(5), Wd(4)); // 등받이 살, 윗단
    f.Save(path);
  }

  // 책장: 바닥 0.7칸(u) x 2칸(v), 뒤(u = 0)가 왼쪽 뒷벽, 앞은 오른쪽 앞면
  public static void Bookshelf(string path) {
    var f = new IsoFurn(11, 32, 46);
    Color[] books = { P(PINK, 5), P(YELLOW, 5), P(BLUE, 4), P(GREEN, 4), P(PURPLE, 4), P(TEAL, 4), P(ORANGE, 5) };
    f.Box(0, 11, 0, 32, 0, 36, Wd(6), Wd(4), Wd(5), (face, a, b) => {
      if (face != 2) return null;
      if (a < 2 || a > 30 || b < 2 || b > 34) return null;                     // 바깥 틀
      double sb = b < 12.5 ? b - 2 : b < 24 ? b - 13.5 : b - 25;                // 칸 안 높이
      if ((b >= 11.5 && b < 13.5) || (b >= 23 && b < 25)) return Wd(6);        // 선반 판
      int col = (int)Math.Floor((a - 2) / 2.5), shelf = b < 12 ? 0 : b < 24 ? 1 : 2;
      int k = (col * 3 + shelf * 5) % 9;
      double bh = 6 + (k % 3);                                                 // 책 높이
      if (k >= books.Length || sb > bh + 0.5) return P(ORANGE, 0);             // 빈 곳 = 어두운 안쪽
      if ((a - 2) % 2.5 < 0.5) return P(ORANGE, 0);                            // 책 사이 틈
      return books[k];
    });
    f.Box(2, 7, 4, 9, 36, 41, P(ORANGE, 5), P(ORANGE, 4), P(ORANGE, 3), (face, a, b) => face == 0 ? (Color?)P(ORANGE, 0) : null);
    f.Blob(4.5, 6.5, 44.5, 5, 4, GREEN, 5);
    f.Blob(3, 5, 47, 3, 2.5, GREEN, 6);
    f.Save(path);
  }

  // 협탁 + 버섯 스탠드: 1칸
  public static void Nightstand(string path) {
    var f = new IsoFurn(16, 16, 32);
    f.Box(1.5, 14.5, 1, 14, 0, 13, Wd(6), Wd(5), Wd(4), (face, a, b) =>
      face == 1 && ((int)b == 6) ? (Color?)Wd(3) : (face == 1 && (int)a == 6 && ((int)b == 9 || (int)b == 3)) ? (Color?)P(YELLOW, 6) : null);
    f.Box(6.5, 9.5, 6, 9, 13, 21, P(KHAKI, 7), P(KHAKI, 6), P(KHAKI, 5));        // 버섯 대
    f.Blob(8, 7.5, 25, 9, 7, YELLOW, 6, true);                                     // 버섯 갓
    f.Dot(5, 9, 27, P(YELLOW, 7)); f.Dot(10, 6, 28, P(YELLOW, 7)); f.Dot(9.5, 10, 25.5, P(YELLOW, 7));
    f.Save(path);
  }

  // 화분: 1칸. flowers 면 분홍 꽃
  public static void Plant(string path, bool flowers) {
    var f = new IsoFurn(16, 16, 30);
    f.Box(4, 12, 4, 12, 0, 8, P(ORANGE, 5), P(ORANGE, 4), P(ORANGE, 3), (face, a, b) =>
      face == 0 && a > 1 && a < 7 && b > 1 && b < 7 ? (Color?)P(ORANGE, 0) : (face != 0 && b > 6) ? (Color?)P(ORANGE, face == 1 ? 5 : 4) : null);
    if (flowers) {
      f.Blob(8, 8, 14, 7, 5.5, GREEN, 4);
      f.Blob(6, 6, 18, 5, 4, GREEN, 5);
      f.Blob(10, 9, 17, 4.5, 3.5, GREEN, 5);
      f.Blob(6.5, 8.5, 21, 2, 2, PINK, 5); f.Blob(11, 7, 21, 2, 2, PINK, 6); f.Blob(9, 11, 18, 2, 2, PINK, 5);
    } else {
      f.Blob(8, 8, 13, 6.5, 5, GREEN, 4);
      f.Blob(5.5, 9, 18, 4.5, 4, GREEN, 5);
      f.Blob(10.5, 6, 19, 4.5, 4, GREEN, 5);
      f.Blob(8, 7, 24, 4, 3.5, GREEN, 6);
    }
    f.Save(path);
  }
}
'@
$art = "C:\Users\guny0\Desktop\유니티\PhotoIdle\Assets\Resources\Art"
$chin = [IsoFurn]::Bed("$art\bed.png", $false)
[void][IsoFurn]::Bed("$art\bed_blanket.png", $true)
[IsoFurn]::Desk("$art\desk.png")
[IsoFurn]::Chair("$art\chair.png")
[IsoFurn]::Bookshelf("$art\bookshelf.png")
[IsoFurn]::Nightstand("$art\nightstand.png")
[IsoFurn]::Plant("$art\plant.png", $false)
[IsoFurn]::Plant("$art\plant_flower.png", $true)
"bed chin pixel (top-left): $($chin[0]), $($chin[1])"
