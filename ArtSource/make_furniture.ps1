# 방 가구를 직접 그립니다 (AI 생성 없음). Sprout Lands 느낌: 큼직한 상자 모양, 파스텔, 같은 계열의 진한 색 테두리.
# 모든 가구는 방과 같은 2:1 아이소메트릭 격자 위에 상자(box)와 둥근 덩어리(blob)를 쌓아 만듭니다.
#   좌표: u = 칸 c 방향(화면 오른쪽 아래), v = 칸 r 방향(화면 왼쪽 아래), h = 높이. 한 칸 = 16.
#   가구가 차지하는 바닥이 정확히 u 0..U, v 0..V 라서 벽(u = 0 또는 v = 0 쪽)을 뚫고 들어가지 않습니다.
#   그림 크기 = (U+V+16) x ((U+V)/2 + Hmax + 16), 바닥 앞쪽 꼭짓점이 왼쪽 아래 기준 (8+U, 8) 픽셀 → WorldBuilder 의 피벗.
#   {이름}_back.png 는 같은 가구를 바닥 가운데 기준 180도 돌린 그림 (뒷모습). 같은 그리기 명령을 좌표만 돌려서 다시 그리고,
#   그리는 순서는 상자끼리 앞뒤를 따져 먼 것부터 정합니다. 뒷면에는 앞면 무늬(화면·서랍·책)를 그리지 않고 윗면 무늬만 돌려 그립니다.
# 실행 (PowerShell): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\make_furniture.ps1)))
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;

public class IsoFurn {
  // ── CatRoomFree 에셋의 차분한 파스텔에서 뽑은 색 (8색씩 12계열, 어두운 → 밝은) ──
  static readonly string[] Pal = (
    "834E52,8A5D5D,956868,B17575,D5ADA5,EAD1D1,F1D8CE,FEF4E8," +   // ROSE 먼지 낀 장미색
    "3F3431,4E403B,5C504C,60504D,6E5E5B,786A67,8E7874,9C867F," +   // DARK 화분·책장 안쪽
    "B5AA9D,C3BEAE,D6D0BF,DFD9C8,E7E1CF,EFEBDA,FDFDEF,FEFBEC," +   // CREAM 손잡이
    "1E3A30,234337,254E3E,2F6852,3B8366,5E9C80,7FB096,A3C9B4," +   // GREEN 진한 잎
    "454A37,555C43,636A4D,8CA694,A9BFAA,B5D1BD,C6CDB0,E1EAD9," +   // SAGE
    "4D6D7C,567895,748EA6,8CA694,9DBBB0,B5D1BD,C8DECF,E1EEE6," +   // MINT 방석
    "3A5267,49657D,567D9F,678BAA,82A9CA,B5D8E0,D7E3ED,FAFCFE," +   // BLUE 먼지 낀 파랑
    "4A4656,5A5468,696571,726983,978DAA,B3AAC4,D3CDE0,F0EBF4," +   // LILAC
    "4A4656,5A5468,696571,726983,978DAA,B3AAC4,D3CDE0,F0EBF4," +   // LILAC (책)
    "754F41,9C6A57,B57E69,BF9780,DCAC8E,E8B293,F3D5B9,FCF6E4," +   // WOOD 복숭아빛 원목
    "C3BEAE,CDC6B4,D6D0BF,DFD9C8,E7E1CF,EFEBDA,FDFDEF,FEFBEC," +   // IVORY 모니터·베개·상판
    "515151,6E6E6E,8A8A8A,A3A3A3,BFBFBF,CACACA,E6E6E6,EDEDED").Split(','); // GREY
  public static Color P(int ramp, int i) { int rgb = Convert.ToInt32(Pal[ramp * 8 + Math.Max(0, Math.Min(7, i))], 16); return Color.FromArgb(255, rgb >> 16, (rgb >> 8) & 255, rgb & 255); }
  // 계열 번호 (이름은 예전 그대로, 색은 위 표)
  public const int PINK = 0, ORANGE = 1, YELLOW = 2, GREEN = 3, SAGE = 4, TEAL = 5, BLUE = 6, INDIGO = 7, PURPLE = 8, WOOD = 9, KHAKI = 10, GREY = 11;

  static Dictionary<int, int[]> _index;
  static int[] Find(Color c) {
    if (_index == null) { _index = new Dictionary<int, int[]>(); for (int r = 0; r < 12; r++) for (int i = 0; i < 8; i++) _index[P(r, i).ToArgb()] = new[] { r, i }; }
    int[] ri; return _index.TryGetValue(c.ToArgb(), out ri) ? ri : null;
  }
  // 테두리: 나무는 진한 복숭아색, 화분(DARK)은 가장 진한 색, 나머지는 같은 계열에서 4단계 진한 색
  static Color Outline(Color c) {
    var ri = Find(c); if (ri == null) return P(WOOD, 1);
    if (ri[0] == WOOD) return P(WOOD, 1);
    if (ri[0] == ORANGE) return P(ORANGE, 0);
    return P(ri[0], ri[1] - 4);
  }
  static Color Lighter(Color c) { var ri = Find(c); return ri == null ? c : P(ri[0], ri[1] + 1); }

  // ── 그림판 ──
  public readonly int U, V, Hmax, W, H;
  const int M = 8;
  readonly Color[,] px; readonly bool[,] on;
  readonly bool back;
  public IsoFurn(int U, int V, int Hmax, bool back = false) {
    this.U = U; this.V = V; this.Hmax = Hmax; this.back = back;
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
  // h0Head: 뒷모습에서 보이는 머리 쪽 면(원래 v = v0 면)을 이 높이부터만 그림 (-1 = h0). 이불 머리 쪽 끝이 매트리스 속까지 두껍게 보이지 않게
  public void Box(double u0, double u1, double v0, double v1, double h0, double h1, Color top, Color left, Color right, Detail d = null, bool outline = true, double h0Head = -1) {
    if (back) {
      // 180도 돌림: 차지하는 범위를 뒤집고, 윗면 무늬만 돌려서 씀 (보이는 옆면은 원래 뒷면이라 민무늬)
      double nu0 = U - u1, nu1 = U - u0, nv0 = V - v1, nv1 = V - v0, du = u1 - u0, dv = v1 - v0;
      Detail nd = d == null ? null : (Detail)((face, a, b) => face == 0 ? d(0, du - a, dv - b) : null);
      Record(nu0, nu1, nv0, nv1, h0, h1, false, () => DrawBox(nu0, nu1, nv0, nv1, h0, h1, top, left, right, nd, outline, h0Head));
      return;
    }
    DrawBox(u0, u1, v0, v1, h0, h1, top, left, right, d, outline);
  }
  void DrawBox(double u0, double u1, double v0, double v1, double h0, double h1, Color top, Color left, Color right, Detail d, bool outline, double h0Left = -1) {
    BeginLayer();
    const double s = 0.25;
    for (double a = u0; a <= u1 + 1e-9; a += s) for (double h = h0Left >= 0 ? h0Left : h0; h <= h1 + 1e-9; h += s) {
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
    if (back) {
      double nu = U - u, nv = V - v;
      Record(nu - 1, nu + 1, nv - 1, nv + 1, h - ry * 0.6, h + ry, true, () => DrawBlob(nu, nv, h, rx, ry, ramp, shade, flatBottom));
      return;
    }
    DrawBlob(u, v, h, rx, ry, ramp, shade, flatBottom);
  }
  void DrawBlob(double u, double v, double h, double rx, double ry, int ramp, int shade, bool flatBottom) {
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
  public void Dot(double u, double v, double h, Color c) {
    if (back) { double nu = U - u, nv = V - v; dots.Add(() => DrawDot(nu, nv, h, c)); return; }
    DrawDot(u, v, h, c);
  }
  void DrawDot(double u, double v, double h, Color c) { int x = (int)Math.Floor(X(u, v)), y = (int)Math.Floor(Y(u, v, h)); if (x >= 0 && y >= 0 && x < W && y < H) { px[x, y] = c; on[x, y] = true; } }

  // ── 뒷모습: 그리기 명령을 모아 두었다가 먼 것부터 그림 ──
  class Prim { public double u0, u1, v0, v1, h0, h1; public bool blob; public int index; public Action draw; }
  readonly List<Prim> prims = new List<Prim>();
  readonly List<Action> dots = new List<Action>();
  void Record(double u0, double u1, double v0, double v1, double h0, double h1, bool blob, Action draw) {
    prims.Add(new Prim { u0 = u0, u1 = u1, v0 = v0, v1 = v1, h0 = h0, h1 = h1, blob = blob, index = prims.Count, draw = draw });
  }
  // a 를 b 보다 먼저 그려야 함: 어느 한 축에서 a 가 완전히 b 의 뒤(카메라에서 멀리) 또는 아래.
  // 겹쳐 있어서 가릴 수 없으면(이불과 매트리스, 둥근 덩어리끼리) 원래 그린 순서
  static bool Before(Prim a, Prim b) {
    if (a.blob && b.blob) return a.index < b.index;
    const double e = 0.01;
    bool ab = a.u1 <= b.u0 + e || a.v1 <= b.v0 + e || a.h1 <= b.h0 + e;
    bool ba = b.u1 <= a.u0 + e || b.v1 <= a.v0 + e || b.h1 <= a.h0 + e;
    if (ab != ba) return ab;
    return a.index < b.index;
  }
  void Flush() {
    // 원래 순서를 뒤집은 것(돌리면 앞뒤가 바뀌니)을 기본으로, 먼저 그려야 할 것이 남아 있지 않은 것부터 하나씩
    var left = new List<Prim>(prims); left.Reverse();
    while (left.Count > 0) {
      int pick = 0;
      for (int i = 0; i < left.Count; i++) {
        bool free = true;
        for (int j = 0; j < left.Count && free; j++) if (j != i && Before(left[j], left[i])) free = false;
        if (free) { pick = i; break; }
      }
      left[pick].draw(); left.RemoveAt(pick);
    }
    foreach (var d in dots) d();
    prims.Clear(); dots.Clear();
  }

  public void Save(string path) {
    if (back) Flush();
    var bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb);
    for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) if (on[x, y]) bmp.SetPixel(x, y, px[x, y]);
    bmp.Save(path, ImageFormat.Png); bmp.Dispose();
  }

  // ───────────────────────── 가구 ─────────────────────────
  static Color Wd(int i) { return P(WOOD, i - 1); }   // 나무색 (한 단계 진하게 써서 꿀색 원목 느낌)

  // 침대: 바닥 2칸(u) x 3칸(v), 머리판이 v = 0 (오른쪽 뒷벽) 쪽. blanketOnly 면 잘 때 머리 위에 덮을 이불 + 발판만
  // headboardOnly: 뒷모습에서 잘 때 머리 앞에 덧그릴 머리판만 (머리판이 카메라 쪽에 옴)
  public static double BackHeadH = 26, BackFootH = 16;   // 뒷모습 침대 판 높이 (머리 쪽 = 카메라 쪽): 앞모습과 같이 높은 판이 머리 쪽
  public static int[] Bed(string path, bool blanketOnly, bool back = false, bool headboardOnly = false) {
    var f = new IsoFurn(32, 48, 26, back);
    Detail panel = (face, a, b) => (face == 1 && a > 4 && a < 28 && b > 6 && b < 20) ? (Color?)(((int)a == 5 || (int)a == 27 || (int)b == 7 || (int)b == 19) ? Wd(3) : Wd(5)) : null;
    // 뒷모습도 높은 판이 머리 쪽(카메라 쪽). 누운 얼굴은 잘 때 반투명해지는 머리판 덮개(bed_headboard_back) 너머로 보임
    double headH = back ? BackHeadH : 26, footH = back ? BackFootH : 16;
    if (headboardOnly) {
      f.Box(0, 32, 0, 4, 0, headH, Wd(6), Wd(5), Wd(4), panel);
      f.Save(path);
      return null;
    }
    if (!blanketOnly) {
      f.Box(0, 32, 0, 4, 0, headH, Wd(6), Wd(5), Wd(4), panel);                    // 머리판
      f.Box(0, 32, 4, 45, 0, 9, Wd(5), Wd(4), Wd(3));                            // 틀
      f.Box(1, 31, 4, 44, 9, 13, P(KHAKI, 7), P(KHAKI, 6), P(KHAKI, 5));         // 매트리스
      f.Box(6, 26, 6, 15, 13, 17, P(KHAKI, 7), P(KHAKI, 6), P(KHAKI, 5),         // 크림색 베개
        (face, a, b) => face == 0 && (a < 1.5 || a > 18.5 || b < 1.5 || b > 7.5) ? (Color?)P(KHAKI, 6) : null);
    }
    // 이불: 먼지 낀 파랑, 접힌 윗단은 밝게, 바느질 점 무늬
    f.Box(0.5, 31.5, 18, 45, 9, 14.5, P(BLUE, 4), P(BLUE, 3), P(BLUE, 2), (face, a, b) => {
      if (face == 0 && b < 5) return (Color?)(b < 4.2 ? P(BLUE, 6) : P(BLUE, 3));
      if (face == 0 && ((int)Math.Floor(a) % 6 == 3) && ((int)Math.Floor(b) % 6 == 2)) return P(BLUE, 5);
      if (face == 1 && b > 4 && ((int)Math.Floor(a) % 6 == 3)) return P(BLUE, 4);
      return null;
    }, true, 13);   // 머리 쪽 끝은 매트리스 위(13)부터: 뒷모습에서 두꺼운 판처럼 보이지 않게
    if (!(back && blanketOnly))   // 뒷모습 이불만 그림(잘 때 머리 위에 덮음)에는 발판 없음: 먼 발판이 틀을 덮어 버림
    f.Box(0, 32, 45, 48, 0, footH, Wd(6), Wd(5), Wd(4), (face, a, b) => (face == 1 && a > 4 && a < 28 && b > 4 && b < 12) ? (Color?)(((int)a == 5 || (int)a == 27 || (int)b == 5 || (int)b == 11) ? Wd(3) : Wd(5)) : null); // 발판
    f.Save(path);
    // 잘 때 턱이 놓일 곳: 이불 윗단 가운데 (u 18, v 18, h 14.5) → 왼쪽 위 기준 픽셀.
    // 뒷모습: 이불 윗단 가운데 (돌린 자리, u 16 v 30) 와, 머리를 올릴 베개 가운데 (u 16, v 37, h 16)
    if (!back) return new[] { (int)Math.Round(f.X(18, 18)), (int)Math.Round(f.Y(18, 18, 14.5)) };
    return new[] { (int)Math.Round(f.X(16, 30)), (int)Math.Round(f.Y(16, 30, 14.5)), (int)Math.Round(f.X(16, 37)), (int)Math.Round(f.Y(16, 37, 16)) };
  }

  // 컴퓨터 책상: 바닥 2칸(u) x 1칸(v), 뒤(v = 0)가 오른쪽 뒷벽. 앞(v+)에 의자가 옴
  public static void Desk(string path, bool back = false) {
    var f = new IsoFurn(32, 16, 36, back);
    f.Box(1, 4, 1, 4, 0, 17, 9, 5); f.Box(28, 31, 1, 4, 0, 17, 9, 4);           // 뒷다리
    f.Box(19, 31, 1, 15, 4, 17, Wd(5), Wd(4), Wd(3), (face, a, b) =>           // 서랍장
      face == 1 && ((int)b == 6 || (int)b == 11) ? (Color?)Wd(2) : (face == 1 && (int)a == 6 && ((int)b == 8 || (int)b == 13)) ? (Color?)P(YELLOW, 6) : null);
    f.Box(1, 4, 12, 15, 0, 17, 9, 5);                                            // 앞다리
    f.Box(0, 32, 0, 16, 17, 20, P(KHAKI, 7), P(KHAKI, 5), P(KHAKI, 4));          // 아이보리 상판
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
  public static void Chair(string path, bool back = false) {
    var f = new IsoFurn(16, 16, 26, back);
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
  public static void Bookshelf(string path, bool back = false) {
    var f = new IsoFurn(11, 32, 46, back);
    Color[] books = { P(PINK, 4), P(YELLOW, 6), P(BLUE, 4), P(GREEN, 5), P(PURPLE, 4), P(TEAL, 4), P(BLUE, 2) };
    Color inside = P(WOOD, 2);                                                   // 책장 안쪽 (진한 복숭아색)
    f.Box(0, 11, 0, 32, 0, 36, Wd(6), Wd(4), Wd(5), (face, a, b) => {
      if (face != 2) return null;
      if (a < 2 || a > 30 || b < 2 || b > 34) return null;                     // 바깥 틀
      double sb = b < 12.5 ? b - 2 : b < 24 ? b - 13.5 : b - 25;                // 칸 안 높이
      if ((b >= 11.5 && b < 13.5) || (b >= 23 && b < 25)) return Wd(6);        // 선반 판
      int col = (int)Math.Floor((a - 2) / 2.5), shelf = b < 12 ? 0 : b < 24 ? 1 : 2;
      int k = (col * 3 + shelf * 5) % 9;
      double bh = 6 + (k % 3);                                                 // 책 높이
      if (k >= books.Length || sb > bh + 0.5) return inside;                   // 빈 곳 = 안쪽
      if ((a - 2) % 2.5 < 0.5) return inside;                                  // 책 사이 틈
      return books[k];
    });
    f.Box(2, 7, 4, 9, 36, 41, P(ORANGE, 5), P(ORANGE, 4), P(ORANGE, 3), (face, a, b) => face == 0 ? (Color?)P(ORANGE, 0) : null);
    f.Blob(4.5, 6.5, 44.5, 5, 4, GREEN, 5);
    f.Blob(3, 5, 47, 3, 2.5, GREEN, 6);
    f.Save(path);
  }

  // 협탁 + 버섯 스탠드: 1칸
  public static void Nightstand(string path, bool back = false) {
    var f = new IsoFurn(16, 16, 32, back);
    f.Box(1.5, 14.5, 1, 14, 0, 13, Wd(6), Wd(5), Wd(4), (face, a, b) =>
      face == 1 && ((int)b == 6) ? (Color?)Wd(3) : (face == 1 && (int)a == 6 && ((int)b == 9 || (int)b == 3)) ? (Color?)P(YELLOW, 6) : null);
    f.Box(6.5, 9.5, 6, 9, 13, 21, P(KHAKI, 7), P(KHAKI, 6), P(KHAKI, 5));        // 버섯 대
    f.Blob(8, 7.5, 25, 9, 7, PINK, 5, true);                                       // 장미색 버섯 갓
    f.Dot(5, 9, 27, P(PINK, 7)); f.Dot(10, 6, 28, P(PINK, 7)); f.Dot(9.5, 10, 25.5, P(PINK, 7));
    f.Save(path);
  }

  // 화분: 1칸. flowers 면 분홍 꽃
  public static void Plant(string path, bool flowers, bool back = false) {
    var f = new IsoFurn(16, 16, 30, back);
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
$art = Join-Path (Get-Location) 'Assets\Resources\Art'
$chin = [IsoFurn]::Bed("$art\bed.png", $false)
[void][IsoFurn]::Bed("$art\bed_blanket.png", $true)
[IsoFurn]::Desk("$art\desk.png")
[IsoFurn]::Chair("$art\chair.png")
[IsoFurn]::Bookshelf("$art\bookshelf.png")
[IsoFurn]::Nightstand("$art\nightstand.png")
[IsoFurn]::Plant("$art\plant.png", $false)
[IsoFurn]::Plant("$art\plant_flower.png", $true)
# 뒷모습 (180도 돌림)
$chinBack = [IsoFurn]::Bed("$art\bed_back.png", $false, $true)
[void][IsoFurn]::Bed("$art\bed_blanket_back.png", $true, $true)
[void][IsoFurn]::Bed("$art\bed_headboard_back.png", $false, $true, $true)
[IsoFurn]::Desk("$art\desk_back.png", $true)
[IsoFurn]::Chair("$art\chair_back.png", $true)
[IsoFurn]::Bookshelf("$art\bookshelf_back.png", $true)
[IsoFurn]::Nightstand("$art\nightstand_back.png", $true)
[IsoFurn]::Plant("$art\plant_back.png", $false, $true)
[IsoFurn]::Plant("$art\plant_flower_back.png", $true, $true)
"bed chin pixel (top-left): $($chin[0]), $($chin[1])  back: blanket edge $($chinBack[0]), $($chinBack[1]) pillow $($chinBack[2]), $($chinBack[3])"
