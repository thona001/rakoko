# 주인공 서 있는 그림(Hero/{방향}.png)으로 8프레임 걷기(walk_*)와 6프레임 숨쉬기(idle_*)를 만듭니다. AI 생성 없이 픽셀을 직접 옮깁니다.
# ※ 4방향(남서·남동·북동·북서) 걷기는 이제 import_walk_v3.ps1 (PixelLab 그림) 이 넣음: 이걸 다시 돌리면 그 뒤에 import_walk_v3.ps1 도 돌리고 walk_blink_south-* 는 지울 것.
#  다리 A를 반 → 끝까지 → 반 들고(팔 A 앞, 팔 B 뒤, 몸 1px 위로) → 서기 → 다리 B로 똑같이 → 서기
# 다리 범위: x0, x1, 위(치마 밑단 아래 첫 줄: 허벅지 맨살·스타킹 윗단까지 다리와 같이 움직이게), 아래(신발 끝 줄).
# 팔 범위: x0, x1, 어깨 줄, 손끝 줄. 팔은 어깨를 축으로 돌리고(RotArm), 팔이 비운 자리의 치마는 서 있을 때 모양 그대로 둡니다.
# forward: 그 방향으로 걸을 때 화면에서 손이 앞으로 가는 쪽 (+1 오른쪽, -1 왼쪽).
# 그림을 바꾸면 이 숫자들도 다시 봐야 합니다.
# 실행 (PowerShell): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\make_walk.ps1)))
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
public static class HeroWalkMaker3 {
  // 얼굴 옆 머리 가닥 (흰 브릿지에서 이어져 어깨까지 늘어진 연보라 가닥): 뿌리(상자 윗줄)는 그대로, 끝으로 갈수록 옆으로 흔들림.
  // 카메라 쪽 머리라 몸 위에 그림. 가닥이 비킨 자리는 가닥 바깥 이웃(움직이는 반대쪽) 색으로 메움 (어깨 위면 어깨, 허공이면 투명).
  public static int[] Lock;
  static bool IsWhite(Color c) { return c.A > 0 && c.R > 0xD8 && c.G > 0xD8 && c.B > 0xE0; }
  static void MoveLock(Bitmap o, Color[,] px, int[] box, double hx, int ty) {
    int W = o.Width, H = o.Height;
    for (int y = box[2]; y <= box[3]; y++) {
      int s = RoundAway(hx * (y - box[2]) / (box[3] - box[2]));
      int oy = y + ty;
      if (s == 0 || oy < 0 || oy >= H) continue;
      var on = new bool[W];
      for (int x = box[0]; x <= box[1]; x++) on[x] = HairColor(px[x, y]) || IsWhite(px[x, y]);   // 흰 브릿지도 가닥의 일부
      var row = new Color[W]; for (int x = 0; x < W; x++) row[x] = o.GetPixel(x, oy);
      var res = (Color[])row.Clone();
      int dir = Math.Sign(s);
      for (int x = box[0]; x <= box[1]; x++) if (on[x]) { int k = x - dir; while (k >= 0 && k < W && on[k]) k -= dir; res[x] = k >= 0 && k < W ? row[k] : Clear; }
      for (int x = box[0]; x <= box[1]; x++) if (on[x] && x + s >= 0 && x + s < W) res[x + s] = px[x, y];
      for (int x = 0; x < W; x++) if (res[x] != row[x]) o.SetPixel(x, oy, res[x]);
    }
  }
  static bool Skin(Color c) { return c.A > 0 && c.R >= c.B && c.R >= 0x70; }
  static bool Dark(Color c) { return c.A > 0 && c.R + c.G + c.B < 0x150; }

  // 등 뒤 머리카락 색 (남색 머리 + 라벤더 끝). 치마(#131422)와 외곽선(#080D17)은 빠져 있습니다
  static readonly int[] HairRgb = { 0x242739, 0x1D1F2F, 0xAFB8F5, 0x7C87C2, 0x9B9FC6, 0xB0C8EA, 0x6974A3,
                                    0x383D5A, 0x202741, 0x2E2C52, 0x334184, 0x93A0DD, 0xF7F7FC };   // 마지막: 흰 브릿지 (왼쪽 위 그림의 귀 밑 가닥·삐침도 머리카락으로)
  static bool HairColor(Color c) {
    if (c.A == 0) return false;
    int rgb = (c.R << 16) | (c.G << 8) | c.B;
    return Array.IndexOf(HairRgb, rgb) >= 0;
  }

  static void Swing(Bitmap o, int[] arm, double swing, int dy) { Swing(o, arm, swing, dy, Skin); }

  // Scale2x (EPX): 돌릴 때 도트가 깨지지 않게 8배로 매끈하게 키우는 데 씀 (make_sleep 과 같은 방식)
  static Color[,] Up2(Color[,] s) {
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

  // 팔을 어깨(팔 맨 윗줄 가운데)를 축으로 돌립니다. swing = 손끝이 옆으로 가는 픽셀, depth = 팔 길이 +/- (앞으로 흔든 팔은 카메라 쪽이라 길게).
  // 1) 팔을 떼어 낸 자리는 몸으로 메움: 치마 가장자리는 서 있을 때 보이는 그대로(팔 안쪽 끝선 자리)라서, 팔이 움직여도 치마 모양이 변하지 않음.
  // 2) 팔 속살(테두리 뺀 것)만 돌리고, 테두리는 새로 그림: 바깥(투명) 쪽은 팔 바깥 테두리 색, 몸 위는 팔 안쪽 테두리 색.
  static void RotArm(Bitmap o, int[] arm, double swing, int dy, double depth) {
    if (Math.Abs(swing) < 0.5) return;
    // 팔 피부·팔 테두리: 붉은 기가 있는 색만 (치마의 회색 줄 0x868385 같은 색은 빼야 팔과 같이 안 돌아감)
    Func<Color, bool> Skin = c => c.A > 0 && c.R >= 0x70 && c.R >= c.B && c.R - c.G >= 0x10;
    Func<Color, bool> Line = c => c.A > 0 && (Dark(c) || (Skin(c) && c.R < 0xA0));   // 테두리 (빨강·자주·검정)
    Func<Color, bool> Outline = c => !Skin(c) && Dark(c);
    Color Clear = Color.FromArgb(0, 0, 0, 0);
    int W = o.Width, H = o.Height;
    int x0 = arm[0], x1 = arm[1], y0 = arm[2] + dy, y1 = arm[3] + dy;
    var orig = new Color[W, H];
    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) orig[x, y] = o.GetPixel(x, y);
    var mask = new bool[W, H];
    int top = -1, bot = -1; double sumX = 0; int nTop = 0;
    for (int y = Math.Max(0, y0); y <= y1 + 1 && y < H; y++) {
      int a = -1, b = -1;
      for (int x = x0; x <= x1; x++) {
        var c = orig[x, y];
        bool m = y <= y1 && Skin(c);
        if (!m && Outline(c))
          for (int k = 0; k < 4 && !m; k++) {
            if (k == 2) continue;   // 피부 바로 위 테두리는 소매 끝선이라 팔과 같이 돌리지 않음
            int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 3 ? -1 : 0);
            m = nx >= x0 && nx <= x1 && ny >= y0 && ny <= y1 && ny >= 0 && Skin(orig[nx, ny]);
          }
        if (m) { if (a < 0) a = x; b = x; }
      }
      if (a < 0) continue;
      while (a - 1 >= 0 && Skin(orig[a - 1, y])) a--;
      while (b + 1 < W && Skin(orig[b + 1, y])) b++;
      if (a - 1 >= 0 && Outline(orig[a - 1, y])) a--;
      if (b + 1 < W && Outline(orig[b + 1, y])) b++;
      for (int x = a; x <= b; x++) mask[x, y] = true;
      if (top < 0) top = y;
      bot = y;
      if (y == top) { for (int x = a; x <= b; x++) { sumX += x + 0.5; nTop++; } }
    }
    if (top < 0) return;
    double px = sumX / nTop, py = top;
    int inward = (x0 + x1) / 2 < W / 2 ? 1 : -1;
    int keep = top + 2;   // 어깨 쪽 두 줄은 남겨 둠: 돌린 팔 위끝이 들려도 어깨와 이어져 보이게

    // 팔 테두리 색 (가장 많이 쓰인 색): 투명에 닿은 것 = 바깥, 몸에 닿은 것 = 안쪽
    var cntOut = new System.Collections.Generic.Dictionary<int, int>();
    var cntIn = new System.Collections.Generic.Dictionary<int, int>();
    for (int y = top; y <= bot; y++) for (int x = 0; x < W; x++) {
      if (!mask[x, y] || !Line(orig[x, y])) continue;
      bool toClear = false, toBody = false;
      for (int k = 0; k < 4; k++) {
        int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
        if (nx < 0 || nx >= W || ny < 0 || ny >= H || mask[nx, ny]) continue;
        if (orig[nx, ny].A == 0) toClear = true; else toBody = true;
      }
      // 몸 쪽 테두리는 어두운 자주색만 (빨간 테두리는 바깥선이라, 몸 위에 그으면 팔이 빨갛게 떠 보임)
      var d = toClear ? cntOut : toBody && orig[x, y].R < 0x70 ? cntIn : null;
      if (d == null) continue;
      int key = orig[x, y].ToArgb(); int v; d.TryGetValue(key, out v); d[key] = v + 1;
    }
    Func<System.Collections.Generic.Dictionary<int, int>, Color, Color> Most = (d, def) => {
      int best = -1, bk = 0; foreach (var kv in d) if (kv.Value > best) { best = kv.Value; bk = kv.Key; }
      return best < 0 ? def : Color.FromArgb(bk);
    };
    Color lineOut = Most(cntOut, Color.FromArgb(255, 0x7F, 0x26, 0x36)), lineIn = Most(cntIn, Color.FromArgb(255, 0x4F, 0x2A, 0x3F));

    // 1) 팔 자리를 몸으로 메움
    // 손 아래 몸(치마) 가장자리: 팔 밑 1~4줄에서 가장 바깥 불투명 픽셀
    int yB = -1, eB = 0; Color edgeC = Color.FromArgb(255, 0x08, 0x0D, 0x17);
    for (int y = bot + 1; y <= bot + 4 && y < H && yB < 0; y++) {
      int lo = Math.Max(0, x0 - 3), hi = Math.Min(W - 1, x1 + 3);
      for (int i = 0; i <= hi - lo; i++) {
        int x = inward > 0 ? lo + i : hi - i;   // 바깥부터
        if (orig[x, y].A > 0 && !mask[x, y]) { yB = y; eB = x; if (Dark(orig[x, y])) edgeC = orig[x, y]; break; }
      }
    }
    for (int y = keep; y <= bot; y++) for (int x = 0; x < W; x++) {
      if (!mask[x, y]) continue;
      Color inC = Clear, outC = Clear;
      for (int xx = x + inward; xx >= 0 && xx < W; xx += inward) if (!mask[xx, y]) { inC = orig[xx, y]; break; }
      for (int xx = x - inward; xx >= 0 && xx < W; xx -= inward) if (!mask[xx, y]) { outC = orig[xx, y]; break; }
      if (inC.A > 0 && outC.A > 0) { o.SetPixel(x, y, inC); continue; }   // 팔이 몸 안쪽에만 걸친 줄
      // 팔 안쪽 끝 픽셀(바로 안쪽이 몸) = 서 있을 때 치마가 끝나 보이던 자리: 치마 테두리로. 그 바깥은 비움
      bool innerEnd = inC.A > 0 && x + inward >= 0 && x + inward < W && !mask[x + inward, y];
      o.SetPixel(x, y, innerEnd ? edgeC : Clear);
    }

    // 2) 팔 속살만 떼어 내서 돌림 (8배로 키운 그림에서 가장 가까운 점)
    int bx0 = Math.Max(0, x0 - 3), bx1 = Math.Min(W - 1, x1 + 3), by0 = top, by1 = Math.Min(H - 1, bot + 1);
    int bw = bx1 - bx0 + 1, bh = by1 - by0 + 1;
    var spr = new Color[bw, bh];
    for (int y = by0; y <= by1; y++) for (int x = bx0; x <= bx1; x++)
      spr[x - bx0, y - by0] = mask[x, y] && !Line(orig[x, y]) ? orig[x, y] : Clear;
    var big = Up2(Up2(Up2(spr)));
    const int K = 8;
    double len = bot - py + 1;
    // 두 팔이 같은 각도로 흔들리게: 짧게 보이는 팔(몸 뒤 팔)은 손이 덜 움직임
    double ang = Math.Atan2(swing, Math.Max(len, 16)), cs = Math.Cos(ang), sn = Math.Sin(ang), kk = (len + depth) / len;
    int pad = (int)Math.Ceiling(Math.Abs(swing)) + (int)Math.Ceiling(Math.Abs(depth)) + 2;
    var R = new bool[W, H];
    int ry0 = Math.Max(0, by0 - pad), ry1 = Math.Min(H - 1, by1 + pad), rx0 = Math.Max(0, bx0 - pad), rx1 = Math.Min(W - 1, bx1 + pad);
    for (int y = ry0; y <= ry1; y++)
      for (int x = rx0; x <= rx1; x++) {
        double vx = x + 0.5 - px, vy = y + 0.5 - py;
        double ux = vx * cs - vy * sn, uy = (vx * sn + vy * cs) / kk;   // 돌린 걸 되돌리고 늘인 걸 줄여서 원래 팔의 점
        int gx = (int)Math.Floor((px + ux - bx0) * K), gy = (int)Math.Floor((py + uy - by0) * K);
        if (gx < 0 || gy < 0 || gx >= bw * K || gy >= bh * K) continue;
        var c = big[gx, gy];
        if (c.A > 0) { o.SetPixel(x, y, c); R[x, y] = true; }
      }
    // 남겨 둔 어깨 두 줄의 속살도 팔로 침 (테두리가 그 사이를 가르지 않게)
    for (int y = top; y < keep; y++) for (int x = 0; x < W; x++) if (mask[x, y] && !Line(orig[x, y])) R[x, y] = true;

    // 3) 테두리 새로 그림 (팔 위끝 줄부터, 상하좌우로 닿은 곳)
    var edge = new bool[W, H];
    for (int y = Math.Max(keep, ry0); y <= ry1; y++) for (int x = rx0; x <= rx1; x++) {
      if (R[x, y]) continue;
      bool touch = false;
      for (int k = 0; k < 4 && !touch; k++) {
        int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
        touch = nx >= 0 && nx < W && ny >= 0 && ny < H && R[nx, ny];
      }
      edge[x, y] = touch;
    }
    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++)
      if (edge[x, y]) o.SetPixel(x, y, o.GetPixel(x, y).A == 0 ? lineOut : lineIn);

    // 외톨이 픽셀 정리: 상하좌우 이웃 중 불투명이 하나 이하인 점은 지움
    for (int y = Math.Max(1, ry0); y <= Math.Min(H - 2, ry1); y++)
      for (int x = Math.Max(1, rx0); x <= Math.Min(W - 2, rx1); x++) {
        if (o.GetPixel(x, y).A == 0) continue;
        int n = (o.GetPixel(x - 1, y).A > 0 ? 1 : 0) + (o.GetPixel(x + 1, y).A > 0 ? 1 : 0) + (o.GetPixel(x, y - 1).A > 0 ? 1 : 0) + (o.GetPixel(x, y + 1).A > 0 ? 1 : 0);
        if (n <= 1) o.SetPixel(x, y, Clear);
      }
  }

  // 팔(또는 머리카락)을 위쪽 기준으로 기울이듯 옮깁니다. 맨 아래 줄에서 swing 픽셀, 맨 위 줄에서 0.
  // part: 옮길 픽셀인지 (팔은 피부색, 머리카락은 머리카락 색)
  static void Swing(Bitmap o, int[] arm, double swing, int dy, Func<Color, bool> part) {
    if (Math.Abs(swing) < 0.5) return;
    Func<Color, bool> Outline = c => !part(c) && Dark(c);
    int x0 = arm[0], x1 = arm[1], y0 = arm[2] + dy, y1 = arm[3] + dy;
    int W = o.Width, H = o.Height;
    // 팔 = 범위 안의 피부 + 그 피부에 맞닿은 어두운 외곽선 (손끝 아래 외곽선 줄까지 같이 옮기려고)
    var mask = new bool[W, H];
    for (int y = Math.Max(0, y0); y <= y1 + 1 && y < H; y++)
      for (int x = x0; x <= x1; x++) {
        var c = o.GetPixel(x, y);
        if (y <= y1 && part(c)) { mask[x, y] = true; continue; }
        if (!Outline(c)) continue;
        for (int k = 0; k < 4; k++) {
          int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0);
          if (nx >= x0 && nx <= x1 && ny >= y0 && ny <= y1 && ny < H && part(o.GetPixel(nx, ny))) { mask[x, y] = true; break; }
        }
      }
    for (int y = Math.Max(0, y0); y <= y1 + 1 && y < H; y++) {
      int s = (int)Math.Round(swing * (double)(Math.Min(y, y1) - y0) / (y1 - y0), MidpointRounding.AwayFromZero);
      if (s == 0) continue;
      // 원래 줄을 먼저 복사해 두고 옮깁니다 (옮긴 픽셀을 다시 옮기지 않게)
      var row = new Color[W];
      for (int i = 0; i < W; i++) row[i] = o.GetPixel(i, y);
      // 한 줄의 팔은 외곽선 때문에 여러 조각으로 나뉠 수 있어서, 처음부터 끝까지 한 덩어리로 옮깁니다
      int a = -1, b = -1;
      for (int i = x0; i <= x1; i++) if (mask[i, y]) { if (a < 0) a = i; b = i; }
      if (a >= 0) {
        // 손끝이 범위 밖으로 조금 삐져나와도 이어진 피부는 같이 옮깁니다
        while (a - 1 >= 0 && part(row[a - 1])) a--;
        while (b + 1 < o.Width && part(row[b + 1])) b++;
        // 팔 양옆의 어두운 외곽선 한 픽셀도 같이 옮깁니다 (안 그러면 외곽선 색이 번져 보입니다)
        if (a - 1 >= 0 && Outline(row[a - 1])) a--;
        if (b + 1 < o.Width && Outline(row[b + 1])) b++;
        // 비는 자리는 팔 뒤쪽 이웃 색으로 채웁니다 (몸이면 몸 색, 바깥이면 투명)
        int behindX = s > 0 ? a - 1 : b + 1;
        Color fill = behindX >= 0 && behindX < o.Width ? row[behindX] : Color.FromArgb(0, 0, 0, 0);
        for (int i = a; i <= b; i++) o.SetPixel(i, y, fill);
        for (int i = a; i <= b; i++) { int tx = i + s; if (tx >= 0 && tx < o.Width) o.SetPixel(tx, y, row[i]); }
      }
    }
  }

  // 8프레임 한 주기: 다리 A 반 → A 끝까지 → A 반 → 서기 → 다리 B 반 → B 끝까지 → B 반 → 서기
  // {어느 다리(1=A, -1=B, 0=없음), 얼마나(0, 1=반, 2=끝까지)}
  static readonly int[,] Cycle = { {1,1}, {1,2}, {1,1}, {0,0}, {-1,1}, {-1,2}, {-1,1}, {0,0} };

  static readonly Color Clear = Color.FromArgb(0, 0, 0, 0);

  // 몸통(어깨·가슴) 높이: 반 들기 -bob/2, 끝까지 -bob(위로), 발이 닿는 순간 +1(살짝 눌림)
  static int TorsoY(int f, int bob) {
    int amt = Cycle[((f % 8) + 8) % 8, 1];
    return amt == 0 ? 1 : -(bob * amt / 2);
  }

  // 판단은 원본(px)으로 하고 그리기는 새 그림(o)에 합니다. 순서: 다리 → 몸통 → 머리 → 등 뒤 머리카락 → 팔 → 양옆 머리카락(몸 뒤).
  // backHair: 몸 위에 늘어진 머리카락 상자들 {x0,x1,y0,y1, ...} (null 이면 없음). 상자 안의 머리카락 색만 옮깁니다.
  // neck: 머리가 끝나는 줄 (이 줄부터 몸통). hair: 머리카락 상자들 {x0,x1,y0,y1, ...} — 상자 안 픽셀은 전부 머리카락이어야 합니다.
  // 서 있을 때 숨쉬기 6프레임: 천천히 들이쉬고(위로 1px) 잠깐 머물렀다 내쉽니다
  static readonly int[] Breath = { 0, 0, -1, -1, -1, 0 };

  static readonly Color SkinColor = Color.FromArgb(255, 0xF5, 0xD8, 0xE6);
  static readonly Color LashColor = Color.FromArgb(255, 0x08, 0x0D, 0x17);

  // 눈 감기: eyes = {x0,x1,y0,y1,감은 눈 선의 줄, ...}. 상자 안의 눈 픽셀(머리카락·피부가 아닌 것)을 피부색으로 덮고
  // 양 끝이 1px 올라간 속눈썹 선(‿)을 그립니다.
  // 비스듬한 얼굴(남서·남동)은 두 눈 높이가 다르니, 두 감은 눈 선이 같은 기울기(두 눈 가운데를 잇는 선)를 따라가게 그려서
  // 눈이 따로 놀지 않게 합니다.
  static void CloseEyes(Color[,] px, int[] eyes) {
    int n = eyes.Length / 5;
    var lx0 = new int[n]; var lx1 = new int[n];   // 실제 눈이 있던 가로 범위
    for (int i = 0; i < n; i++) {
      int e = i * 5, x0 = eyes[e], x1 = eyes[e + 1], y0 = eyes[e + 2], y1 = eyes[e + 3], yl = eyes[e + 4];
      lx0[i] = int.MaxValue; lx1[i] = int.MinValue;
      for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++) {
          var c = px[x, y];
          int rgb = (c.R << 16) | (c.G << 8) | c.B;
          bool darkHair = rgb == 0x242739 || rgb == 0x1D1F2F || rgb == 0x202741;   // 앞머리 (라벤더는 눈동자에도 쓰여서 빼지 않음)
          if (c.A == 0 || (darkHair && yl >= 0)) continue;   // yl < 0 인 상자: 머리카락 색으로 칠한 눈 테두리라 같이 지움 (선은 안 그림)
          bool skinLike = c.R >= 0xE0 && c.G >= 0x90 && c.R - c.G >= 0x10;   // 분홍빛 피부·볼터치는 그대로 (흰 하이라이트는 덮음)
          if (skinLike) continue;
          px[x, y] = SkinColor;
          if (y >= yl - 2 && y <= yl + 2) { lx0[i] = Math.Min(lx0[i], x); lx1[i] = Math.Max(lx1[i], x); }
        }
    }
    // 두 눈 가운데를 잇는 기울기 (눈이 하나면 수평)
    double slope = 0;
    if (n >= 2 && lx0[0] <= lx1[0] && lx0[1] <= lx1[1]) {
      double c0 = (lx0[0] + lx1[0]) / 2.0, c1 = (lx0[1] + lx1[1]) / 2.0;
      if (Math.Abs(c1 - c0) > 1) slope = (eyes[9] - eyes[4]) / (c1 - c0);
    }
    for (int i = 0; i < n; i++) {
      if (lx0[i] > lx1[i] || eyes[i * 5 + 4] < 0) continue;
      int yl = eyes[i * 5 + 4];
      double cx = (lx0[i] + lx1[i]) / 2.0;
      int prevY = int.MinValue;
      for (int x = lx0[i]; x <= lx1[i]; x++) {
        bool end = x == lx0[i] || x == lx1[i];
        int y = yl + (int)Math.Round(slope * (x - cx), MidpointRounding.AwayFromZero) - (end ? 1 : 0);
        px[x, y] = LashColor;
        // 기울기 때문에 2줄 이상 건너뛰면 사이를 이어 끊기지 않게
        if (prevY != int.MinValue && Math.Abs(y - prevY) > 1)
          for (int gy = Math.Min(y, prevY) + 1; gy < Math.Max(y, prevY); gy++) px[x, gy] = LashColor;
        prevY = y;
      }
    }
  }

  // idle=true 면 걷기 대신 숨쉬기 프레임(idle_{방향}_{번호}.png)을 만듭니다. 다리·팔은 움직이지 않습니다.
  // eyes 가 있으면 눈 감은 그림으로 만들어 이름에 blink_ 를 붙입니다 (idle_blink_{방향}_{번호}.png, walk_blink_...).
  // chest: 가슴·넥타이 (null 이면 없음, 뒷모습) = {가슴 x0,x1,y0,y1, 매듭 x0,x1,y0,y1, 넥타이 x0,x1,y0,y1, 메울 쪽(+1 오른쪽/-1 왼쪽)}.
  //  - 가슴(상자 안 옷, 살색·매듭 빼고)은 통째로 1px 바운스: 발을 떼면 살짝 처졌다가 위로 튀어 오르고 (WalkBounce / IdleBounce).
  //    옮기고 드러난 줄은 그 바깥 줄 색으로 메워서 제자리에 남는 줄이 없게 합니다.
  //  - 넥타이(남색·집게·외곽선)는 가슴에서 떼어 매듭 밑에 매달고, 가슴이 올라가면 같이 올라가고 내려갈 때는 한 프레임 늦게
  //    내려옵니다. 걸을 때 끝이 가슴보다 늦게 좌우로 흔들립니다.
  //    넥타이 자리는 메울 쪽 옆 옷 색으로 채워 둡니다 (넥타이가 옆으로 가도 그 밑이 보이게).
  static readonly int[] WalkBounce = { 1, -1, 0, 0, 1, -1, 0, 0 };   // 몸통 대비: 떼는 순간 처짐(+1) → 꼭대기에서 더 올라감(-1)
  static readonly int[] IdleBounce = { 1, 0, 0, -1, 0, 0 };           // 들이쉰 다음 프레임 1px 더 위, 내쉰 다음 프레임 1px 더 아래
  static readonly int[] TieRgb = { 0x1D2861, 0x997F79, 0x080D17 };   // 넥타이 남색, 집게, 외곽선
  static int RoundAway(double v) { return (int)Math.Round(v, MidpointRounding.AwayFromZero); }
  public static void Make(string dir, string d, int[] legA, int[] legB, int[] armA, int[] armB, int forward,
                          int lift, int swing, int bob, int sway, int neck, int[] hair, int[] backHair, bool idle, int[] eyes, int[] chest, int idleTop) {
    var src = new Bitmap(dir + "\\" + d + ".png");
    int W = src.Width, H = src.Height;
    var px = new Color[W, H];
    for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) px[x, y] = src.GetPixel(x, y);
    src.Dispose();
    if (eyes != null) CloseEyes(px, eyes);
    // 숨쉬기는 예전 경계(idleTop) 그대로: 걷기 다리 범위를 치마 밑단까지 올려도 숨쉬기 그림은 바뀌지 않게
    int bodyTop = idle && idleTop > 0 ? idleTop : Math.Min(legA[2], legB[2]);

    // 머리카락은 따로 떼어 둡니다
    var isHair = new bool[W, H];
    var hairT = new double[W, H];   // 상자 안에서 뿌리(0) → 끝(1)
    for (int h = 0; h + 3 < hair.Length; h += 4)
      for (int x = hair[h]; x <= hair[h + 1]; x++)
        for (int y = hair[h + 2]; y <= hair[h + 3]; y++)
          if (px[x, y].A > 0) { isHair[x, y] = true; hairT[x, y] = (double)(y - hair[h + 2]) / (hair[h + 3] - hair[h + 2]); }
    var basePx = new Color[W, H];
    for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) basePx[x, y] = isHair[x, y] ? Clear : px[x, y];

    int frames = idle ? Breath.Length : Cycle.GetLength(0);
    for (int f = 0; f < frames; f++) {
      int side = idle ? 0 : Cycle[f, 0], amt = idle ? 0 : Cycle[f, 1];
      int ty = idle ? Breath[f] : TorsoY(f, bob);                                   // 몸통
      int hy = ty;                                                                    // 머리는 몸통과 함께 움직임 (따로 튀지 않게)
      int tipY = idle ? Breath[(f - 1 + frames) % frames] : TorsoY(f - 1, bob);     // 머리카락 끝만 한 프레임 늦게 따라옴
      // 머리카락 좌우: 걸음에 맞춰 한 프레임 늦게 흔들림 (서 있을 때는 안 흔들림)
      int[] swayPat = { 1, 2, 1, 0, -1, -2, -1, 0 };
      double hx = idle ? 0 : swayPat[((f - 1) % 8 + 8) % 8] * sway / 2.0;

      var o = new Bitmap(W, H, PixelFormat.Format32bppArgb);
      var set = new Func<int, int, Color, bool>((x, y, c) => { if (x < 0 || y < 0 || x >= W || y >= H) return false; o.SetPixel(x, y, c); return true; });

      // 1) 다리 (그대로) + 몸통이 올라가서 생긴 틈은 다리 맨 윗줄을 늘려 채움
      for (int x = 0; x < W; x++) for (int y = bodyTop; y < H; y++) if (basePx[x, y].A > 0) o.SetPixel(x, y, basePx[x, y]);
      if (idle) for (int y = bodyTop + ty; y < bodyTop; y++) for (int x = 0; x < W; x++) if (basePx[x, bodyTop].A > 0) set(x, y, basePx[x, bodyTop]);   // 걷기는 아래에서 다리 전체를 고르게 늘림 (한 줄만 늘리면 줄무늬)
      if (!idle) {
        // 디딘 발은 몸 뒤로, 공중에 든 발은 앞으로 보낸다. 무릎은 제자리에 둔다.
        int[] stride = { -3, 0, 3, 5, 3, 0, -3, -5 };   // 보폭 ±5: 몸이 가는 거리에 비해 발이 덜 미끄러지게 (걷기 속도 0.9, 1초 14장과 맞춤)
        foreach (var leg in new[] { legA, legB })
          for (int x = leg[0]; x <= leg[1]; x++)
            for (int y = leg[2]; y <= leg[3] + 1 && y < H; y++) o.SetPixel(x, y, Clear);
        foreach (var L in new[] { legA, legB }) {
          int sign = L == legA ? 1 : -1;
          int legLift = side == sign ? lift * amt / 2 : 0;
          for (int x = L[0]; x <= L[1]; x++) { int prevT = int.MinValue; for (int y = L[2]; y <= L[3] + 1 && y < H; y++) {
            int t2 = y - (int)Math.Round(legLift * (double)(y - L[2]) / (L[3] - L[2]), MidpointRounding.AwayFromZero);   // 발은 끝까지, 허벅지는 조금만 들어서 무릎이 굽는 느낌 (통째로 올리면 종아리가 짧아져 보임)
            t2 += (int)Math.Round(ty * (1.0 - (double)(y - L[2]) / (L[3] - L[2])), MidpointRounding.AwayFromZero);   // 다리 윗부분은 몸통을 따라 오르내리고 발은 바닥에: 몸이 올라가면 다리가 고르게 늘어남
            if (t2 < L[2] + ty || basePx[x, y].A == 0) { prevT = int.MinValue; continue; }
            double reach = (double)(t2 - L[2]) / (L[3] - legLift - L[2]);
            int dx = (int)Math.Round(forward * sign * stride[f] * Math.Min(1.0, reach));
            int dy = (int)Math.Round(0.5 * dx * forward * (d.StartsWith("south") ? 1 : -1), MidpointRounding.AwayFromZero);   // 앞으로 내민 발은 카메라 쪽(앞모습이면 아래), 뒤로 뺀 발은 반대쪽: 옆으로만 움직이면 두 발이 가운데로 모여 엇갈려 보임
            if (prevT != int.MinValue) for (int gy = prevT + 1; gy < t2 + dy; gy++) set(x + dx, gy, basePx[x, y]);   // 아래로 밀려 빈 줄은 메움
            set(x + dx, t2 + dy, basePx[x, y]);
            prevT = t2 + dy;
          } }
        }
      }

      // 2) 몸통 (neck ~ 다리 위)
      for (int y = neck; y < bodyTop; y++) for (int x = 0; x < W; x++) if (basePx[x, y].A > 0) set(x, y + ty, basePx[x, y]);
      // 머리가 몸통보다 더 올라가면 목 부분 틈을 몸통 첫 줄로 채움
      for (int y = neck + hy; y < neck + ty; y++) for (int x = 0; x < W; x++) if (basePx[x, neck].A > 0) set(x, y, basePx[x, neck]);

      // 2-1) 가슴 바운스 + 따로 매달린 넥타이
      if (chest != null) {
        int kx0 = chest[4], kx1 = chest[5], ky0 = chest[6], ky1 = chest[7];
        int nx0 = chest[8], nx1 = chest[9], ny0 = chest[10], ny1 = chest[11], fillDir = chest[12];
        Func<int, int, bool> knot = (x, y) => x >= kx0 && x <= kx1 && y >= ky0 && y <= ky1;
        Func<int, int, bool> tie = (x, y) => {
          if (x < nx0 || x > nx1 || y < ny0 || y > ny1) return false;
          var c = basePx[x, y]; int rgb = (c.R << 16) | (c.G << 8) | c.B;
          return c.A > 0 && (Array.IndexOf(TieRgb, rgb) >= 0 || (rgb == 0x131422 && y <= chest[3]));   // 가슴 아래 같은 색은 치마
        };
        // 넥타이를 뺀 몸통: 넥타이 자리는 메울 쪽으로 가장 가까운 옷 색
        var noTie = new Color[W, H];
        for (int x = 0; x < W; x++) for (int y = 0; y < H; y++) {
          int sx = x;
          while (tie(sx, y)) sx += fillDir;
          noTie[x, y] = basePx[sx, y];
          if (sx != x) set(x, y + ty, noTie[x, y]);
        }
        Func<int, int, bool> body = (x, y) => { var c = noTie[x, y]; return c.A > 0 && !Skin(c) && !knot(x, y); };
        int b = (idle ? IdleBounce : WalkBounce)[f];
        if (b != 0)
          for (int x = chest[0]; x <= chest[1]; x++)
            for (int ys = chest[2]; ys <= chest[3]; ys++) {
              if (!body(x, ys)) continue;
              int ye = ys;
              while (ye + 1 <= chest[3] && body(x, ye + 1)) ye++;
              // 드러나는 줄: 바깥 줄 색 (살색이면 끝 줄을 늘림). 팔(살색)·매듭 위에는 안 그림
              Action<int, Color> put = (y, c) => { if (!knot(x, y) && !Skin(o.GetPixel(x, y + ty))) set(x, y + ty, c); };
              if (b < 0) { var c = noTie[x, ye + 1]; put(ye, Skin(c) ? noTie[x, ye] : c); }
              else       { var c = noTie[x, ys - 1]; put(ys, Skin(c) ? noTie[x, ys] : c); }
              for (int y = ys; y <= ye; y++) put(y + b, noTie[x, y]);
              ys = ye;
            }
        // 넥타이 위아래: 가슴이 올라가면 바로 같이 올라가고, 내려갈 때는 한 프레임 늦게 (= 이번·지난 프레임 가슴 높이 중 높은 쪽)
        Func<int, int> bustY = k => { k = (k % frames + frames) % frames; return (idle ? Breath[k] : TorsoY(k, bob)) + (idle ? IdleBounce : WalkBounce)[k]; };
        int dt = Math.Min(bustY(f), bustY(f - 1)) - ty;   // 몸통 대비
        // 좌우: 걸을 때 끝이 머리카락보다 한 프레임 더 늦게 1px
        int[] tiePat = { 1, 2, 1, 0, -1, -2, -1, 0 };
        int tip = idle ? 0 : RoundAway(tiePat[((f - 2) % 8 + 8) % 8] / 2.0);
        Func<int, int> tieX = y => RoundAway(tip * (double)(y - ny0) / (ny1 - ny0));
        for (int y = ny0; y <= ny1; y++)
          for (int x = nx0; x <= nx1; x++)
            if (tie(x, y)) set(x + tieX(y), y + ty + dt, basePx[x, y]);
        // 넥타이가 내려가 매듭과 벌어지면 윗줄을 늘려 잇고, 올라가면 매듭 밑으로 들어가게 매듭을 다시 그림
        for (int g = 0; g < dt; g++)
          for (int x = nx0; x <= nx1; x++) if (tie(x, ny0)) set(x, ny0 + ty + g, basePx[x, ny0]);
        for (int y = ky0; y <= ky1; y++)
          for (int x = kx0; x <= kx1; x++) if (basePx[x, y].A > 0) set(x, y + ty, basePx[x, y]);
      }

      // 3) 머리 (몸통 위에 그림)
      for (int y = 0; y < neck; y++) for (int x = 0; x < W; x++) if (basePx[x, y].A > 0) set(x, y + hy, basePx[x, y]);

      // 4) 등 뒤 머리카락: 몸 위에 늘어진 머리를 색으로 골라 끝으로 갈수록 옆으로 흔듭니다 (팔보다 먼저)
      if (backHair != null)
        for (int h = 0; h + 3 < backHair.Length; h += 4)
          Swing(o, new[] { backHair[h], backHair[h + 1], backHair[h + 2], backHair[h + 3] }, hx * 1.5, ty, HairColor); // 길어서 조금 더 크게

      // 5) 팔
      if (side != 0) {
        int armSwing = swing * amt / 2;
        double sA = side * forward * armSwing, sB = -sA, face = d.StartsWith("south") ? 1 : -1;
        if (armA != null) RotArm(o, armA, sA, ty, Math.Sign(sA * forward) * face);   // 앞으로 흔든 팔은 1px 길게 (카메라 쪽)
        if (armB != null) RotArm(o, armB, sB, ty, Math.Sign(sB * forward) * face);
      }

      // 6) 양옆 머리카락: 뿌리는 머리를 따라가고 끝으로 갈수록 늦게·옆으로 흔들림. 몸 뒤에 그립니다
      // 머리카락이 늘어나면 중간에 빈 줄이 생기니, 위 픽셀을 아래로 이어 그려 메웁니다
      for (int x = 0; x < W; x++) {
        int prevNy = int.MinValue, prevNx = 0; Color prevC = Clear;
        for (int y = 0; y < H; y++) {
          if (!isHair[x, y]) { prevNy = int.MinValue; continue; }
          double t = hairT[x, y];
          int nx = x + (int)Math.Round(hx * t, MidpointRounding.AwayFromZero);
          int ny = y + (int)Math.Round(hy + (tipY - hy) * t, MidpointRounding.AwayFromZero);
          if (prevNy != int.MinValue)
            for (int gy = prevNy + 1; gy < ny; gy++)
              if (prevNx >= 0 && prevNx < W && gy >= 0 && gy < H && o.GetPixel(prevNx, gy).A == 0) o.SetPixel(prevNx, gy, prevC);
          if (nx >= 0 && ny >= 0 && nx < W && ny < H && o.GetPixel(nx, ny).A == 0) o.SetPixel(nx, ny, px[x, y]);
          prevNy = ny; prevNx = nx; prevC = px[x, y];
        }
      }

      if (Lock != null && !idle) MoveLock(o, px, Lock, hx, ty);   // 얼굴 옆 가닥 (흰 브릿지 포함)
      o.Save(dir + "\\" + (idle ? "idle_" : "walk_") + (eyes != null ? "blink_" : "") + d + "_" + f + ".png", ImageFormat.Png);
      o.Dispose();
    }
  }
}
'@
$dir = Join-Path (Get-Location) 'Assets\Resources\Art\Hero'
$lift = 4    # 다리를 끝까지 들 때 올라가는 픽셀 (반 동작은 절반)
$swing = 4   # 손끝이 끝까지 흔들릴 때 옆으로 가는 픽셀 (반 동작은 절반)
$bob = 2     # 어깨·가슴이 끝까지 올라가는 픽셀 (발이 닿을 때는 1px 내려감)
$sway = 2    # 머리카락 끝이 옆으로 흔들리는 픽셀
Get-ChildItem $dir -Filter 'walk_*.png' | Remove-Item   # 프레임 수가 바뀌어도 예전 프레임이 남지 않게
Get-ChildItem $dir -Filter 'idle_*.png' | Remove-Item
# 눈 상자: x0,x1,y0,y1,감은 눈 선의 줄 (뒷모습은 눈이 안 보여서 없음). 먼 눈, 가까운 눈 순서 (두 선이 같은 기울기)
$eyesSW = @(16,26,37,46,43,  35,46,41,49,47)
$eyesSE = @(53,63,37,46,43,  33,44,41,49,47,  36,37,44,49,-1)   # 셋째: 머리카락 색으로 칠한 가까운 눈 왼쪽 아래 테두리
# 걷기 → 숨쉬기 → 숨쉬기(눈 감음) → 걷기(눈 감음)
foreach ($mode in 'walk', 'idle', 'blink', 'walkblink') {
  $idle = $mode -eq 'idle' -or $mode -eq 'blink'
  $closed = $mode -eq 'blink' -or $mode -eq 'walkblink'
  $sw = $(if ($closed) { $eyesSW } else { $null })
  $se = $(if ($closed) { $eyesSE } else { $null })
# 가슴·넥타이: 가슴 상자, 매듭 상자, 넥타이 상자 (x0,x1,y0,y1 씩), 넥타이 자리를 메울 옷 쪽. 남동은 남서를 좌우로 뒤집은 숫자 (x → 79 - x)
# 가슴 상자는 63줄부터: 60~62줄은 목 아래 어깨·깃이라, 거기까지 튀면 어깨 선만 끊겨 움직이는 것처럼 보임
$chestSW = @(22, 39, 63, 71,  29, 33, 59, 63,  27, 31, 64, 74,   1)
$chestSE = @(40, 57, 63, 71,  46, 50, 59, 63,  48, 52, 64, 74,  -1)
#                                       다리 A           다리 B           팔 A             팔 B            앞쪽                        목   양옆 머리카락 상자 (x0,x1,y0,y1 ...)        등 뒤 머리카락 상자
[HeroWalkMaker3]::Lock = @(42,54,38,64)   # 얼굴 옆 가닥: 뿌리는 귀 위(38줄), 끝은 손에 닿기 전(64줄)
[HeroWalkMaker3]::Make($dir, 'south-west', @(23,34,85,95), @(35,44,85,97), @(40,49,62,79), @(19,27,68,76), -1, $lift, $swing, $bob, $sway, 57, @(56,72,51,76, 4,19,50,68),                $null,          $idle, $sw, $chestSW, 88)
[HeroWalkMaker3]::Lock = @(26,38,53,64)   # 얼굴 옆 검은 가닥 (흰 줄은 거의 안 보임)
[HeroWalkMaker3]::Make($dir, 'south-east', @(45,56,85,95), @(35,44,85,97), @(30,39,62,79), @(52,60,68,76),  1, $lift, $swing, $bob, $sway, 57, @(60,79,54,76, 28,34,53,64),                $null,          $idle, $se, $chestSE, 88)   # 기본 그림(남서)을 좌우로 뒤집은 숫자
  if ($closed) { continue }   # 뒷모습은 눈이 안 보임
[HeroWalkMaker3]::Lock = $null   # 뒷모습은 가닥이 머리 뒤라 안 흔듦
[HeroWalkMaker3]::Make($dir, 'north-east', @(36,43,81,90), @(44,52,81,94), @(47,58,58,78), @(33,37,62,70),  1, $lift, $swing, $bob, $sway, 58, @(6,21,40,75, 22,31,56,70, 60,72,46,64),  $null,          $idle, $null, $null, 83)
[HeroWalkMaker3]::Make($dir, 'north-west', @(30,38,80,90), @(39,48,80,89), @(23,31,60,72), @(47,55,60,69), -1, $lift, $swing, $bob, $sway, 57, @(10,23,40,72, 56,66,48,64),               @(29,42,56,80), $idle, $null, $null, 82)
}
