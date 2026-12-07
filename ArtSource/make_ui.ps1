# 게임 UI 도트를 직접 그립니다 (AI 생성 없음).
# 모양은 Sprout Lands 느낌: 둥근 모서리, 같은 계열의 진한 테두리, 아래쪽이 두꺼운 "턱", 아이콘은 흰 테두리를 두른 스티커 모양.
# 색은 CatRoomFree 팔레트: 크림 종이, 먼지 낀 남색·파랑, 복숭아, 장미색.
# 결과: Assets/Resources/Art/UI/*.png — 9-slice 테두리 값은 UISkin.cs 에 있습니다.
# 실행 (PowerShell): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\make_ui.ps1)))
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;

public static class UiArt {
  static Color C(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }
  // CatRoomFree 색
  public static readonly Color NavyD = C(0x3A5267), Navy = C(0x49657D), Blue = C(0x678BAA), BlueL = C(0x82A9CA), Sky = C(0xB5D8E0), SkyL = C(0xD7E3ED);
  public static readonly Color Cream = C(0xFEFBEC), White = C(0xFFFFF7), Beige = C(0xE7E1CF), Beige2 = C(0xD6D0BF), Beige3 = C(0xC3BEAE), Beige4 = C(0x98958C);
  public static readonly Color PeachL = C(0xF3D5B9), Peach = C(0xE8B293), PeachD = C(0xDCAC8E), PeachDD = C(0xB57E69), Brown = C(0x9C6A57), BrownD = C(0x754F41);
  public static readonly Color RoseL = C(0xEAD1D1), Rose = C(0xD5ADA5), RoseD = C(0xB17575), RoseDD = C(0x956868);
  public static readonly Color Green = C(0x3B8366), GreenL = C(0x8CA694), GreenD = C(0x254E3E), Grey = C(0xA3A3A3), GreyD = C(0x6E6E6E);

  static void Save(Color?[,] g, string path) {
    int w = g.GetLength(0), h = g.GetLength(1);
    var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
    for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) if (g[x, y].HasValue) bmp.SetPixel(x, y, g[x, y].Value);
    bmp.Save(path, ImageFormat.Png); bmp.Dispose();
  }

  // 둥근 모서리 상자 안인지 (모서리 2px 깎기)
  static bool InRound(int x, int y, int x0, int y0, int x1, int y1) {
    if (x < x0 || x > x1 || y < y0 || y > y1) return false;
    int dx = Math.Min(x - x0, x1 - x), dy = Math.Min(y - y0, y1 - y);
    return !(dx == 0 && dy <= 1 || dy == 0 && dx <= 1);
  }

  /// 판: 테두리(outline), 속(fill), 윗줄 반짝임(hi), 턱 바로 위 그늘(shade), 아래 턱(lip, lipH 줄). top: 위쪽 빈 줄 수 (눌린 버튼)
  public static void Panel(string path, int w, int h, Color outline, Color fill, Color hi, Color shade, Color lip, int lipH, int top) {
    var g = new Color?[w, h];
    int y0 = top, y1 = h - 1;
    for (int x = 0; x < w; x++) for (int y = y0; y <= y1; y++) {
      if (!InRound(x, y, 0, y0, w - 1, y1)) continue;
      bool edge = !InRound(x - 1, y, 0, y0, w - 1, y1) || !InRound(x + 1, y, 0, y0, w - 1, y1) || !InRound(x, y - 1, 0, y0, w - 1, y1) || !InRound(x, y + 1, 0, y0, w - 1, y1);
      Color c = fill;
      if (edge) c = outline;
      else if (y >= y1 - lipH) c = lip;                        // 아래 턱
      else if (y == y1 - lipH - 1) c = shade;                  // 턱 위 그늘
      else if (y == y0 + 1) c = hi;                            // 윗줄 반짝임
      g[x, y] = c;
    }
    Save(g, path);
  }

  /// 안으로 파인 칸 (사진 카드, 글 상자): 위쪽에 그늘
  public static void Slot(string path) {
    int w = 12, h = 12; var g = new Color?[w, h];
    for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) {
      if (!InRound(x, y, 0, 0, w - 1, h - 1)) continue;
      bool edge = !InRound(x - 1, y, 0, 0, w - 1, h - 1) || !InRound(x + 1, y, 0, 0, w - 1, h - 1) || !InRound(x, y - 1, 0, 0, w - 1, h - 1) || !InRound(x, y + 1, 0, 0, w - 1, h - 1);
      g[x, y] = edge ? Beige3 : (y == 1 ? Beige2 : (y == h - 2 ? Cream : Beige));
    }
    Save(g, path);
  }

  /// 말풍선 꼬리 (아래를 가리킴). 맨 윗줄은 말풍선 속색이라 말풍선 테두리 위에 겹쳐 이어집니다
  public static void Tail(string path) {
    int w = 9, h = 6; var g = new Color?[w, h];
    for (int y = 0; y < h; y++) {
      int half = 4 - y;                                        // 위가 넓고 아래로 좁아짐
      for (int x = 4 - half; x <= 4 + half; x++) {
        if (x < 0 || x >= w) continue;
        bool edge = x == 4 - half || x == 4 + half || y == h - 1;
        g[x, y] = (edge && y > 0) ? Navy : Cream;
      }
      if (y == 0) { g[0, 0] = Navy; g[w - 1, 0] = Navy; }
    }
    g[4, h - 1] = Navy;
    Save(g, path);
  }

  // ───── 아이콘: 16x16, 모양을 그린 뒤 진한 테두리 + 흰 스티커 테두리 ─────
  static Color?[,] NewIcon() { return new Color?[16, 16]; }
  static void Px(Color?[,] g, int x, int y, Color c) { if (x >= 0 && y >= 0 && x < 16 && y < 16) g[x, y] = c; }
  static void Disc(Color?[,] g, double cx, double cy, double r, Color c) {
    for (int x = 0; x < 16; x++) for (int y = 0; y < 16; y++) { double dx = x + 0.5 - cx, dy = y + 0.5 - cy; if (dx * dx + dy * dy <= r * r) g[x, y] = c; }
  }
  static void Rect(Color?[,] g, int x0, int y0, int x1, int y1, Color c) { for (int x = x0; x <= x1; x++) for (int y = y0; y <= y1; y++) Px(g, x, y, c); }
  static void Ring(Color?[,] g, Color c) {
    var o = (Color?[,])g.Clone();
    for (int x = 0; x < 16; x++) for (int y = 0; y < 16; y++) {
      if (g[x, y].HasValue) continue;
      bool near = false;
      for (int k = 0; k < 4 && !near; k++) { int nx = x + (k == 0 ? 1 : k == 1 ? -1 : 0), ny = y + (k == 2 ? 1 : k == 3 ? -1 : 0); if (nx >= 0 && ny >= 0 && nx < 16 && ny < 16 && g[nx, ny].HasValue) near = true; }
      if (near) o[x, y] = c;
    }
    Array.Copy(o, g, o.Length);
  }
  static void Sticker(Color?[,] g, Color outline, string path) { Ring(g, outline); Ring(g, White); Save(g, path); }

  public static void Coin(string path) {
    var g = NewIcon();
    Disc(g, 8, 8, 5.6, Peach); Disc(g, 7.4, 7.4, 4.4, PeachL); Disc(g, 8, 8, 3.2, Peach);
    Rect(g, 7, 6, 8, 9, PeachL); Px(g, 6, 4, White); Px(g, 5, 5, White);
    for (int x = 0; x < 16; x++) for (int y = 0; y < 16; y++) if (g[x, y].HasValue && (x - 7.5) + (y - 7.5) > 5) g[x, y] = PeachD; // 오른쪽 아래 그늘
    Sticker(g, PeachDD, path);
  }
  public static void Clock(string path) {
    var g = NewIcon();
    Disc(g, 8, 8.5, 5.6, Cream); Rect(g, 7, 5, 7, 8, NavyD); Rect(g, 8, 8, 10, 8, NavyD);
    Px(g, 7, 3, Beige2); Px(g, 12, 8, Beige2); Px(g, 7, 13, Beige2); Px(g, 2, 8, Beige2);
    Rect(g, 3, 1, 4, 2, Rose); Rect(g, 11, 1, 12, 2, Rose);                   // 자명종 종
    Sticker(g, Navy, path);
  }
  public static void Star(string path) {
    var g = NewIcon();
    // 별: 가운데 + 다섯 끝
    string[] rows = {
      "       ##       ",
      "       ##       ",
      "      ####      ",
      "      ####      ",
      " ############## ",
      "  ############  ",
      "   ##########   ",
      "    ########    ",
      "    ########    ",
      "   ####  ####   ",
      "   ###    ###   ",
      "  ##        ##  " };
    for (int y = 0; y < rows.Length; y++) for (int x = 0; x < 16; x++) if (rows[y][x] == '#') g[x, y + 2] = y < 6 && x < 9 ? PeachL : Peach;
    Px(g, 7, 4, White);
    Sticker(g, PeachDD, path);
  }
  public static void Camera(string path) {
    var g = NewIcon();
    Rect(g, 2, 5, 13, 12, Blue); Rect(g, 2, 5, 13, 6, BlueL); Rect(g, 5, 3, 8, 4, Blue); Rect(g, 11, 4, 12, 4, Rose);
    Disc(g, 7.5, 9, 2.8, NavyD); Disc(g, 7.5, 9, 1.8, Sky); Px(g, 6, 8, White);
    Sticker(g, NavyD, path);
  }
  public static void Book(string path) {
    var g = NewIcon();
    Rect(g, 3, 2, 12, 13, Rose); Rect(g, 3, 2, 4, 13, RoseD);                 // 표지 + 책등
    Rect(g, 6, 5, 10, 8, RoseL); Rect(g, 7, 6, 9, 7, Peach);                  // 표지 사진
    Rect(g, 5, 12, 12, 13, Cream);                                            // 종이
    Sticker(g, RoseDD, path);
  }
  public static void Close(string path) {
    var g = NewIcon();
    for (int i = 0; i < 8; i++) { Px(g, 4 + i, 4 + i, Cream); Px(g, 5 + i, 4 + i, Cream); Px(g, 11 - i, 4 + i, Cream); Px(g, 12 - i, 4 + i, Cream); }
    Ring(g, NavyD); Save(g, path);
  }
  // 설정 버튼 톱니 (파랑 버튼 위에 그리는 크림색, 스티커 테두리 없음)
  public static void Gear(string path) {
    var g = NewIcon();
    for (int x = 0; x < 16; x++) for (int y = 0; y < 16; y++) {
      double dx = x + 0.5 - 8, dy = y + 0.5 - 8, r = Math.Sqrt(dx * dx + dy * dy);
      double a = Math.Atan2(dy, dx) / (2 * Math.PI) * 8;           // 톱니 8개
      bool tooth = Math.Abs(a - Math.Round(a)) < 0.22;
      if (r <= 2.2) continue;                                      // 가운데 구멍
      if (r <= 4.9 || (tooth && r <= 6.6)) g[x, y] = Cream;
    }
    Ring(g, NavyD); Save(g, path);
  }
  // 음소거 버튼: 스피커 (+ 소리 물결 또는 X)
  public static void Speaker(string path, bool muted) {
    var g = NewIcon();
    Rect(g, 2, 6, 4, 9, Cream);
    Rect(g, 5, 5, 5, 10, Cream); Rect(g, 6, 4, 6, 11, Cream); Rect(g, 7, 3, 7, 12, Cream);
    if (!muted) {
      Rect(g, 9, 6, 9, 9, Cream);                                  // 작은 물결
      Px(g, 11, 4, Cream); Rect(g, 12, 5, 12, 10, Cream); Px(g, 11, 11, Cream); // 큰 물결
    } else {
      for (int i = 0; i < 5; i++) { Px(g, 9 + i, 5 + i, RoseL); Px(g, 13 - i, 5 + i, RoseL); }
    }
    Ring(g, NavyD); Save(g, path);
  }
  // 설정 창 줄 머리 아이콘 (크림 판 위 스티커)
  public static void Music(string path) {
    var g = NewIcon();
    Rect(g, 6, 3, 13, 4, Blue);                                    // 기둥을 잇는 막대
    Rect(g, 6, 3, 6, 11, Blue); Rect(g, 13, 3, 13, 10, Blue);      // 기둥
    Disc(g, 4.6, 12.2, 2.3, Blue); Disc(g, 11.6, 11.2, 2.3, Blue); // 머리
    Px(g, 3, 11, BlueL); Px(g, 10, 10, BlueL); Rect(g, 7, 3, 12, 3, BlueL);
    Sticker(g, NavyD, path);
  }
  public static void Bell(string path) {
    var g = NewIcon();
    Disc(g, 8, 7.5, 4.6, Peach); Rect(g, 3, 7, 12, 11, Peach); Rect(g, 2, 11, 13, 12, PeachD);
    Rect(g, 7, 1, 8, 2, PeachD); Disc(g, 8, 13.8, 1.4, PeachDD);
    Px(g, 5, 5, PeachL); Px(g, 5, 6, PeachL); Px(g, 6, 4, PeachL); Px(g, 4, 8, PeachL);
    Sticker(g, PeachDD, path);
  }

  // 상점 버튼: 복숭아색 쇼핑백 (파랑 버튼 위, 스티커)
  public static void Bag(string path) {
    var g = NewIcon();
    Rect(g, 2, 6, 13, 13, Peach); Rect(g, 2, 6, 13, 6, PeachL); Rect(g, 2, 12, 13, 13, PeachD);
    Rect(g, 4, 3, 4, 5, BrownD); Rect(g, 11, 3, 11, 5, BrownD); Px(g, 5, 2, BrownD); Px(g, 10, 2, BrownD); Rect(g, 6, 1, 9, 1, BrownD); // 가는 손잡이 고리
    Px(g, 6, 8, RoseD); Px(g, 7, 8, RoseD); Px(g, 9, 8, RoseD); Px(g, 10, 8, RoseD); Rect(g, 6, 9, 10, 9, RoseD); Rect(g, 7, 10, 9, 10, RoseD); Px(g, 8, 11, RoseD); // 하트
    Ring(g, PeachDD); Ring(g, White);
    for (int x = 5; x <= 10; x++) for (int y = 2; y <= 5; y++) if (g[x, y] != BrownD) g[x, y] = null; // 손잡이 안쪽은 비움
    Px(g, 5, 2, BrownD); Px(g, 10, 2, BrownD);
    for (int x = 2; x <= 13; x++) g[x, 5] = PeachDD;                                            // 가방 윗선
    Save(g, path);
  }
  // 상점 카드용 창문 (하늘색 유리 + 흰 틀)
  public static void WindowIcon(string path) {
    var g = NewIcon();
    Rect(g, 2, 1, 13, 14, White); Rect(g, 4, 3, 11, 12, Sky); Rect(g, 4, 3, 11, 4, Glass3());
    Rect(g, 7, 3, 8, 12, White); Rect(g, 4, 7, 11, 8, White);
    Px(g, 5, 6, SkyL); Px(g, 6, 5, SkyL); Px(g, 10, 10, SkyL);
    Rect(g, 1, 14, 14, 14, Beige2);
    Sticker(g, Beige4, path);
  }
  static Color Glass3() { return C(0x90B1C6); }

  public static void Heart(string path) {
    var g = NewIcon();
    string[] rows = {
      "  ####  ####  ",
      " ###### ######",
      " #############",
      " #############",
      "  ########### ",
      "   #########  ",
      "    #######   ",
      "     #####    ",
      "      ###     ",
      "       #      " };
    for (int y = 0; y < rows.Length; y++) for (int x = 0; x < rows[y].Length; x++) if (rows[y][x] == '#') g[x + 1, y + 3] = Rose;
    Px(g, 4, 5, White); Px(g, 3, 6, RoseL);
    Sticker(g, RoseDD, path);
  }
}
'@
$ui = "C:\Users\guny0\Desktop\유니티\PhotoIdle\Assets\Resources\Art\UI"
New-Item -ItemType Directory -Force $ui | Out-Null
# 크림 종이 판 (HUD, 창)
[UiArt]::Panel("$ui\panel.png", 16, 18, [UiArt]::Navy, [UiArt]::Cream, [UiArt]::White, [UiArt]::Beige, [UiArt]::Beige2, 2, 0)
# 복숭아 리본 (창 제목)
[UiArt]::Panel("$ui\ribbon.png", 16, 16, [UiArt]::PeachDD, [UiArt]::Peach, [UiArt]::PeachL, [UiArt]::PeachD, [UiArt]::PeachDD, 2, 0)
# 파랑 버튼 / 눌림 / 꺼짐
[UiArt]::Panel("$ui\button.png", 16, 18, [UiArt]::NavyD, [UiArt]::Blue, [UiArt]::BlueL, [UiArt]::Blue, [UiArt]::Navy, 3, 0)
[UiArt]::Panel("$ui\button_pressed.png", 16, 18, [UiArt]::NavyD, [UiArt]::Blue, [UiArt]::Blue, [UiArt]::Blue, [UiArt]::Navy, 1, 2)
[UiArt]::Panel("$ui\button_disabled.png", 16, 18, [UiArt]::Beige4, [UiArt]::Beige2, [UiArt]::Beige, [UiArt]::Beige2, [UiArt]::Beige3, 3, 0)
# 복숭아 버튼 (보조)
[UiArt]::Panel("$ui\button_peach.png", 16, 18, [UiArt]::BrownD, [UiArt]::Peach, [UiArt]::PeachL, [UiArt]::Peach, [UiArt]::PeachDD, 3, 0)
[UiArt]::Panel("$ui\button_peach_pressed.png", 16, 18, [UiArt]::BrownD, [UiArt]::Peach, [UiArt]::Peach, [UiArt]::Peach, [UiArt]::PeachDD, 1, 2)
# 사진 카드 틀: 흰색·회색으로 그려서 코드에서 등급 색을 곱해 물들입니다
[UiArt]::Panel("$ui\card.png", 16, 18, [System.Drawing.Color]::FromArgb(255,0x70,0x70,0x70), [System.Drawing.Color]::White, [System.Drawing.Color]::White, [System.Drawing.Color]::FromArgb(255,0xE4,0xE4,0xE4), [System.Drawing.Color]::FromArgb(255,0xC4,0xC4,0xC4), 2, 0)
# 말풍선 + 꼬리, 파인 칸
[UiArt]::Panel("$ui\bubble.png", 12, 12, [UiArt]::Navy, [UiArt]::Cream, [UiArt]::Cream, [UiArt]::Cream, [UiArt]::Cream, 0, 0)
[UiArt]::Tail("$ui\bubble_tail.png")
[UiArt]::Slot("$ui\slot.png")
# 아이콘
[UiArt]::Coin("$ui\icon_coin.png"); [UiArt]::Clock("$ui\icon_clock.png"); [UiArt]::Star("$ui\icon_star.png")
[UiArt]::Camera("$ui\icon_camera.png"); [UiArt]::Book("$ui\icon_book.png"); [UiArt]::Close("$ui\icon_close.png"); [UiArt]::Heart("$ui\icon_heart.png")
[UiArt]::Gear("$ui\icon_gear.png"); [UiArt]::Speaker("$ui\icon_sound.png", $false); [UiArt]::Speaker("$ui\icon_mute.png", $true)
[UiArt]::Music("$ui\icon_music.png"); [UiArt]::Bell("$ui\icon_bell.png")
[UiArt]::Bag("$ui\icon_shop.png"); [UiArt]::WindowIcon("$ui\icon_window.png")
# 조절바: 파인 홈(track), 채워진 부분(fill), 손잡이(knob)
[UiArt]::Panel("$ui\slider_track.png", 12, 10, [UiArt]::Beige3, [UiArt]::Beige, [UiArt]::Beige2, [UiArt]::Beige, [UiArt]::Beige, 0, 0)
[UiArt]::Panel("$ui\slider_fill.png", 12, 10, [UiArt]::Navy, [UiArt]::Blue, [UiArt]::BlueL, [UiArt]::Blue, [UiArt]::Blue, 0, 0)
[UiArt]::Panel("$ui\slider_knob.png", 12, 14, [UiArt]::Navy, [UiArt]::Cream, [UiArt]::White, [UiArt]::Beige, [UiArt]::Beige2, 2, 0)
