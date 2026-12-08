# 배달 음식 그림 (Art/Food/{id}.png 16x16), 배달 봉투 (Art/bag.png, bag_open.png), 하단 버튼 아이콘 (Art/UI/icon_delivery.png).
# AI 생성 없이 글자 그림(한 글자 = 한 픽셀)으로 속을 칠하고, 테두리는 자동으로:
#  - 음식·봉투: 바깥 1px 테두리 = 옆 픽셀 색을 어둡게 (색마다 어울리는 진한 테두리)
#  - UI 아이콘: 다른 아이콘(icon_shop 등)처럼 갈색 테두리 + 그 바깥 크림색 1px
# 실행 (PowerShell, 프로젝트 폴더에서): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\make_food.ps1)))
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
public static class FoodArt {
  static Color C(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }

  // 글자 → 색
  static readonly Dictionary<char, int> Pal = new Dictionary<char, int> {
    {'W',0xFFFFFF},{'w',0xE4E6EC},{'g',0xC9CDD6},{'k',0x8F96A6},
    {'K',0x2F3A33},
    {'R',0xE54B5B},{'r',0xB83A48},{'T',0xD9433F},{'t',0xF0857A},
    {'O',0xD98A3E},{'o',0xF2B45C},
    {'Y',0xF5D76E},{'y',0xD9B44A},{'C',0xF7CF4A},
    {'B',0xD9A066},{'b',0xB57E49},{'c',0xF3D9A4},
    {'G',0x8CC98A},{'H',0x5E9E5C},
    {'P',0xF4B6C8},{'p',0xD98AA0},
    {'U',0x6FB4E8},{'u',0xBFE3F8},{'n',0x3D6E9E},{'M',0xF4F6FB},
    {'E',0x6B4A35},{'e',0xA0704A},{'L',0xD9B99A},{'l',0x3A2A2A},
    {'S',0xF08AB0},{'s',0xFBD3E2},{'V',0x9B6FC4},
  };

  static Color Darken(Color c, double k) {
    return Color.FromArgb(255, (int)(c.R * k), (int)(c.G * k), (int)(c.B * (k + 0.06 > 1 ? 1 : k + 0.06)));
  }

  /// rows: 16 글자 x 16 줄. ui = true 면 UI 아이콘 테두리 (갈색 + 크림).
  public static void Make(string[] rows, string path, bool ui) {
    int H = rows.Length, W = rows[0].Length;
    var bmp = new Bitmap(W, H, PixelFormat.Format32bppArgb);
    var fill = new Color?[W, H];
    for (int y = 0; y < H; y++) {
      if (rows[y].Length != W) throw new Exception(path + ": row " + y + " has " + rows[y].Length + " chars");
      for (int x = 0; x < W; x++) {
        char ch = rows[y][x];
        if (ch == '.') continue;
        int rgb;
        if (!Pal.TryGetValue(ch, out rgb)) throw new Exception(path + ": unknown '" + ch + "'");
        fill[x, y] = C(rgb);
      }
    }
    Func<int, int, bool> In = (x, y) => x >= 0 && y >= 0 && x < W && y < H && fill[x, y].HasValue;
    var outline = new bool[W, H];
    for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
      if (fill[x, y].HasValue) { bmp.SetPixel(x, y, fill[x, y].Value); continue; }
      // 위아래·좌우 이웃 중 칠한 픽셀이 있으면 테두리
      Color? nb = null;
      int[,] d = { { 0, 1 }, { 0, -1 }, { 1, 0 }, { -1, 0 } };
      for (int i = 0; i < 4; i++) if (In(x + d[i, 0], y + d[i, 1])) { nb = fill[x + d[i, 0], y + d[i, 1]]; break; }
      if (!nb.HasValue) continue;
      outline[x, y] = true;
      bmp.SetPixel(x, y, ui ? C(0xB57E69) : Darken(nb.Value, 0.5));
    }
    if (ui) {
      // 테두리 바깥 1px 크림
      for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) {
        if (fill[x, y].HasValue || outline[x, y]) continue;
        bool near = false;
        for (int dy = -1; dy <= 1 && !near; dy++) for (int dx = -1; dx <= 1; dx++) {
          if (dx != 0 && dy != 0) continue;
          int nx = x + dx, ny = y + dy;
          if (nx >= 0 && ny >= 0 && nx < W && ny < H && outline[nx, ny]) { near = true; break; }
        }
        if (near) bmp.SetPixel(x, y, C(0xFFFFF7));
      }
    }
    bmp.Save(path, ImageFormat.Png);
    bmp.Dispose();
  }

  /// 미리보기: 여러 그림을 배율 s 로 나란히 (확인용)
  public static void Sheet(string[] paths, string outPath, int s) {
    var sheet = new Bitmap(paths.Length * (16 * s + 8), 16 * s + 8);
    using (var g = Graphics.FromImage(sheet)) {
      g.Clear(Color.FromArgb(255, 205, 196, 184));
      g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
      g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
      for (int i = 0; i < paths.Length; i++) using (var b = new Bitmap(paths[i]))
        g.DrawImage(b, new Rectangle(i * (16 * s + 8) + 4, 4, b.Width * s, b.Height * s));
    }
    sheet.Save(outPath, ImageFormat.Png);
  }
}
'@

$art = Join-Path (Get-Location) 'Assets\Resources\Art'
$food = Join-Path $art 'Food'
New-Item -ItemType Directory -Force $food | Out-Null

$icons = [ordered]@{
  # ── 먹을 거 ──
  'candy' = @(
    '................',
    '................',
    '................',
    '................',
    '................',
    '.p...PPPPPP...p.',
    '.pp.PPWPPPPP.pp.',
    '.pppPWPPpPPPppp.',
    '.pppPPPpPPPPppp.',
    '.pp.PPpPPPPP.pp.',
    '.p...PPPPPP...p.',
    '................',
    '................',
    '................',
    '................',
    '................')
  'bread' = @(
    '................',
    '................',
    '.....bbbbbb.....',
    '...bbbccccbbb...',
    '..bbccccccccbb..',
    '..bcccccccccWb..',
    '..bccccccccccb..',
    '...bccccccccb...',
    '...bccccccccb...',
    '...bccccccccb...',
    '...bccccccccb...',
    '...bccccccccb...',
    '...bccccccccb...',
    '...bbbbbbbbbb...',
    '................',
    '................')
  'onigiri' = @(
    '................',
    '.......WW.......',
    '......WWWW......',
    '.....WWWWWW.....',
    '.....WWWWWW.....',
    '....WWWWWWWW....',
    '....WWWWWWWW....',
    '...WWWWWWWWWW...',
    '...WWWWWWWWWW...',
    '..WWWWKKKKWWWW..',
    '..WWWKKKKKKWWW..',
    '.WWWWKKKKKKWWWW.',
    '.WWWWKKKKKKWWWW.',
    '.wwwwKKKKKKwwww.',
    '................',
    '................')
  'cup_ramen' = @(
    '................',
    '................',
    '.yyyyyyyyyyyyyy.',
    '.YYYYYYYYYYYYYY.',
    '..WWWWWWWWWWWW..',
    '..WWWWWWWWWWWg..',
    '..RRRRRRRRRRRR..',
    '..RRWWRRRRRRRr..',
    '...RRRRRRRRRr...',
    '...WWWWWWWWWg...',
    '...WWWWWWWWWg...',
    '...WWWWWWWWWg...',
    '....wwwwwwwg....',
    '....wwwwwwwg....',
    '................',
    '................')
  'sandwich' = @(
    '................',
    '................',
    '................',
    '..cccccccccccc..',
    '.cWWWWWWWWWWWWc.',
    '.cWWWWWWWWWWWWc.',
    '.GGHGGHGGHGGHGG.',
    '.PPPPPPPPPPPPPP.',
    '.CCCCCCCCCCCCCC.',
    '..C.CC.CCC.CC...',
    '.cWWWWWWWWWWWWc.',
    '.cWWWWWWWWWWWWc.',
    '..cccccccccccc..',
    '................',
    '................',
    '................')
  'tteokbokki' = @(
    '................',
    '................',
    '................',
    '.....t..tt......',
    '....tTTtTTtt....',
    '...tTTOOTttTt...',
    '..tTtTOOTTtTTt..',
    '..TTTtTTtTTtTT..',
    '.WTTTTTTTTTTTTW.',
    '.WWWWWWWWWWWWWW.',
    '..wWWWWWWWWWWw..',
    '...wwwwwwwwww...',
    '................',
    '................',
    '................',
    '................')
  'burger' = @(
    '................',
    '................',
    '.....BBBBBB.....',
    '...BBBWBBBWBB...',
    '..BBWBBBBBBBWBB.',
    '..BBBBBBWBBBBBB.',
    '.GGHGGHGGHGGHGG.',
    '.CCCCCCCCCCCCCC.',
    '.EEEEEEEEEEEEEE.',
    '.EEEEEEEEEEEEEE.',
    '..BBBBBBBBBBBB..',
    '..bbbbbbbbbbbb..',
    '................',
    '................',
    '................',
    '................')
  'pizza' = @(
    '................',
    '.bbbbbbbbbbbbbb.',
    '.BBBBBBBBBBBBBB.',
    '..CCCCRCCCCCCC..',
    '..CCCRRRCCCRCC..',
    '...CCCRCCCRRR...',
    '...CCCCCCCCRC...',
    '....CCRCCCCC....',
    '....CRRRCCCC....',
    '.....CRCCCC.....',
    '.....CCCCCC.....',
    '......CCCC......',
    '......CCCC......',
    '.......CC.......',
    '................',
    '................')
  'chicken' = @(
    '................',
    '................',
    '....OOOOO.......',
    '...OOooOOOO.....',
    '..OOoOOOOOOO....',
    '..OoOOOOOOOOO...',
    '..OOOOOOOOOOO...',
    '..OOOOOOOOOOO...',
    '...OOOOOOOOOO...',
    '....OOOOOOOO....',
    '......OOOOWW....',
    '..........WWW...',
    '.........WWWWW..',
    '..........WWW...',
    '...........W....',
    '................')
  # ── 마실 거 ──
  'water' = @(
    '......nnnn......',
    '......nnnn......',
    '......uuuu......',
    '.....uuuuuu.....',
    '....uuuuuuuu....',
    '....uWuuuuuu....',
    '....UUUUUUUU....',
    '....UMMMMMMU....',
    '....UUUUUUUU....',
    '....uWuuuuuu....',
    '....uuuuuuuu....',
    '....uWuuuuuu....',
    '....uuuuuuuu....',
    '.....uuuuuu.....',
    '................',
    '................')
  'sports_drink' = @(
    '......WWWW......',
    '......wwww......',
    '.....UUUUUU.....',
    '....UUUUUUUU....',
    '....UuUUUUUU....',
    '....MMMMMMMM....',
    '....MUUUUMMM....',
    '....MMMUUUUM....',
    '....MMMMMMMM....',
    '....UuUUUUUU....',
    '....UUUUUUUU....',
    '....UuUUUUUU....',
    '....UUUUUUUU....',
    '.....UUUUUU.....',
    '................',
    '................')
  'milk' = @(
    '................',
    '.......MM.......',
    '......MMMM......',
    '.....MMMMMMg....',
    '....ggggggggg...',
    '....MMMMMMMMg...',
    '....MMMMMMMMg...',
    '....UUUUUUUUn...',
    '....UMMUUMMUn...',
    '....UUUUUUUUn...',
    '....MMMMMMMMg...',
    '....MMMMMMMMg...',
    '....MMMMMMMMg...',
    '....wwwwwwwwg...',
    '................',
    '................')
  'juice' = @(
    '..........PP....',
    '.........PP.....',
    '....WWWWPPWW....',
    '....uuuuPuuu....',
    '....ooooPooo....',
    '....oOOOPOOo....',
    '....oOOOOOOo....',
    '....oOOOOOOo....',
    '.....oOOOOo.....',
    '.....oOOOOo.....',
    '.....oOOOOo.....',
    '.....oOOOOo.....',
    '.....wwwwww.....',
    '................',
    '................',
    '................')
  'iced_americano' = @(
    '.........KK.....',
    '........KK......',
    '...uuuuuKuuuu...',
    '...uWWWWKWWWu...',
    '....EEEKEEEE....',
    '....EuuEEuuE....',
    '....EuuEEuuE....',
    '....EEEEuuEE....',
    '....EuuEuuEE....',
    '....EuuEEEEE....',
    '....EEEEEEEE....',
    '.....EEEEEE.....',
    '.....uuuuuu.....',
    '................',
    '................',
    '................')
  'bubble_tea' = @(
    '.........ll.....',
    '........ll......',
    '.....uuulluu....',
    '....uuuullu.u...',
    '...uuuuuuuuuu...',
    '....LLLLLLLL....',
    '....LLLLLLLL....',
    '....LLLLLLLL....',
    '....LLLLLLLL....',
    '....LlLLlLlL....',
    '....lLlllLll....',
    '.....llllll.....',
    '.....wwwwww.....',
    '................',
    '................',
    '................')
  'smoothie' = @(
    '..........RR....',
    '.........RR.....',
    '......WWRRW.....',
    '.....WWWRWWW....',
    '....WWWWRWWWW...',
    '....SSSSSSSS....',
    '....SsSSSSSS....',
    '....SSSSSSSS....',
    '....SsSSSSSS....',
    '.....SSSSSS.....',
    '.....SSSSSS.....',
    '.....SSSSSS.....',
    '.....wwwwww.....',
    '................',
    '................',
    '................')
}

$paths = @()
foreach ($k in $icons.Keys) {
  $p = Join-Path $food "$k.png"
  [FoodArt]::Make([string[]]$icons[$k], $p, $false)
  $paths += $p
}

# 배달 봉투 (방 바닥, 32 PPU). 손잡이를 묶은 흰 비닐봉투 / 연 봉투
$bag = @(
  '................',
  '.....WW..WW.....',
  '....W..WW..W....',
  '....W..WW..W....',
  '.....WWWWWW.....',
  '....WWWWWWWw....',
  '...WWWWWWWWWw...',
  '..WWWWWWWWWWwg..',
  '..WWWWWWWWWWwg..',
  '..WWWWWWWWWWwg..',
  '..WWWWWWWWWWwg..',
  '..WWWWWWWWWwgg..',
  '..wwwwwwwwwwgg..',
  '................',
  '................',
  '................')
$bagOpen = @(
  '................',
  '................',
  '................',
  '..W..........W..',
  '..WW........WW..',
  '..WkkkkkkkkkkW..',
  '..WWkkkkkkkkWw..',
  '..WWWWWWWWWWwg..',
  '..WWWWWWWWWWwg..',
  '..WWWWWWWWWWwg..',
  '..WWWWWWWWWWwg..',
  '..WWWWWWWWWwgg..',
  '..wwwwwwwwwwgg..',
  '................',
  '................',
  '................')
[FoodArt]::Make([string[]]$bag, (Join-Path $art 'bag.png'), $false)
[FoodArt]::Make([string[]]$bagOpen, (Join-Path $art 'bag_open.png'), $false)

# 하단 '배달시키기' 버튼 아이콘 (UI 스타일)
$iconBag = @(
  '................',
  '................',
  '.....WW..WW.....',
  '....W..WW..W....',
  '.....WWWWWW.....',
  '....WWWWWWWw....',
  '...WWWWWWWWWw...',
  '...WWWWWWWWwg...',
  '...WWOOOOWWwg...',
  '...WWOooOWWwg...',
  '...WWOOOOWWwg...',
  '...WWWWWWWwgg...',
  '...wwwwwwwwgg...',
  '................',
  '................',
  '................')
[FoodArt]::Make([string[]]$iconBag, (Join-Path $art 'UI\icon_delivery.png'), $true)

$paths += (Join-Path $art 'bag.png'), (Join-Path $art 'bag_open.png'), (Join-Path $art 'UI\icon_delivery.png')
if ($env:FOOD_SHEET) { [FoodArt]::Sheet([string[]]$paths, $env:FOOD_SHEET, 6) }
"made $($paths.Count) images"

