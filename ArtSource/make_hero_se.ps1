# 오른쪽 아래를 보는 주인공(Hero/south-east.png)을 기본 그림(south-west.png)으로 새로 그립니다. AI 생성 없이 픽셀을 직접 다룹니다.
# 처음 받은 캐릭터 설정화(hero_sheet.jpg) 기준:
#  - 오른쪽 눈은 파랑, 왼쪽 눈은 빨강 (왼쪽 눈 밑에 눈물점)
#  - 왼쪽 머리에 흰색·라벤더 가닥, 왼쪽 뒤로 높이 묶은 머리 + 금색 나비 리본
#  - 오른쪽 머리는 검정 (귀 앞으로 내려오는 옆머리)
# 기본 그림(남서)은 왼쪽이 카메라 쪽이라 묶은 머리·리본·흰 가닥이 가까운 쪽(화면 오른쪽)에 다 보입니다.
# 남동은 좌우를 뒤집은 모양이지만 오른쪽이 카메라 쪽이므로:
#  1) 기본 그림을 좌우로 뒤집음 (얼굴·몸 비례가 기본 그림과 똑같음)
#  2) 가까운 쪽(화면 왼쪽): 묶은 머리·리본을 지우고, 그 자리를 머리 윤곽대로 검은 머리로 채움. 흰·라벤더 옆머리는 검정으로
#  3) 눈 색을 바꿈: 가까운 눈(오른쪽 눈) 파랑, 먼 눈(왼쪽 눈) 빨강. 눈물점은 먼 눈 밑으로
#  4) 먼 쪽(화면 오른쪽): 옆머리를 흰·라벤더 가닥으로, 앞머리에 흰 가닥
#  5) 묶은 머리와 나비 리본(기본 그림 그대로)을 머리 오른쪽 위 뒤에 붙임: 머리에 가려지는 곳은 안 그림 → 날개 두 개가 머리 뒤로 보임
# 그다음 make_walk.ps1 (걷기·숨쉬기 프레임), make_sit.ps1 (앉은 그림) 을 다시 실행합니다.
# 실행 (PowerShell): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\make_hero_se.ps1)))
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
public static class HeroSeMaker {
  static int Rgb(Color c) { return (c.R << 16) | (c.G << 8) | c.B; }
  static Color C(int rgb) { return Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255); }
  static bool Ribbon(Color c) { return c.A > 0 && ((c.R - c.B > 50 && c.G > c.B && c.R < 0xF0) || Rgb(c) == 0x5B352A); }
  static bool Skinish(Color c) { return c.R > c.B + 10 && !Ribbon(c); }
  static readonly int[] EarSkin = { 0xF5D8E6, 0xF6BDD3, 0xEA9AB6, 0xCD788F };
  const int Line = 0x080D17, Dark = 0x1D1F2F, Hair = 0x242739, Hi = 0x383D5A;
  const int White = 0xF7F7FC, Lav = 0xAFB8F5, Lav2 = 0x9DAAE6, Lav3 = 0x7C87C2;
  static bool In(int v, params int[] set) { return Array.IndexOf(set, v) >= 0; }

  public static void Make(string swPath, string dst, int[] nearLeft, int[] earBox, int[] nearLock, int lockEnd,
                          int[] eyeNear, int[] eyeFar, int[] moleOld, int[] moleNew,
                          int[] farLock, int[] streak, int[] pony, int ponyDx, int ponyDy) {
    Bitmap s; using (var b = new Bitmap(swPath)) s = new Bitmap(b);
    int W = s.Width, H = s.Height;
    var o = new Bitmap(s); o.RotateFlip(RotateFlipType.RotateNoneFlipX);

    // 2-1) 가까운 쪽 묶은 머리·리본 지우기: 윤곽 왼쪽 끝 열(nearLeft[1]) 까지 전부, 귀만 남김
    for (int y = 0; y < H; y++)
      for (int x = 0; x <= nearLeft[1]; x++) {
        var c = o.GetPixel(x, y);
        bool ear = x >= earBox[0] && x <= earBox[1] && y >= earBox[2] && y <= earBox[3] && (In(Rgb(c), EarSkin) || Rgb(c) == 0x7F2636);
        if (!ear) o.SetPixel(x, y, Color.Transparent);
      }
    // 귀 왼쪽·아래 테두리
    for (int y = earBox[2]; y <= earBox[3] + 1; y++)
      for (int x = earBox[0] - 1; x <= earBox[1]; x++) {
        if (o.GetPixel(x, y).A > 0) continue;
        bool r = In(Rgb(o.GetPixel(x + 1, y)), EarSkin), u = In(Rgb(o.GetPixel(x, y - 1)), EarSkin);
        if (r || u) o.SetPixel(x, y, C(0x7F2636));
      }

    // 2-2) 가까운 쪽 옆머리(귀 앞): 흰·라벤더 → 검정. lockEnd 줄 아래는 지움 (턱 아래까지만)
    for (int y = nearLock[2]; y <= nearLock[3]; y++)
      for (int x = nearLock[0]; x <= (y <= nearLock[5] ? nearLock[4] : nearLock[1]); x++) {
        var c = o.GetPixel(x, y); int v = Rgb(c);
        if (c.A == 0 || Skinish(c) || In(v, 0xEA3F53)) continue;
        if (y > lockEnd) { o.SetPixel(x, y, Color.Transparent); continue; }
        if (In(v, White, 0xD8DEF6)) o.SetPixel(x, y, C(Hair));
        else if (In(v, Lav, Lav2, 0x93A0DD)) o.SetPixel(x, y, C(Dark));
        else if (In(v, Lav3, 0x202741)) o.SetPixel(x, y, C(Hi));
      }
    // 옆머리 끝 테두리
    for (int x = nearLock[0]; x <= nearLock[1]; x++) {
      var c = o.GetPixel(x, lockEnd);
      if (c.A > 0 && !Skinish(c) && o.GetPixel(x, lockEnd + 1).A == 0) o.SetPixel(x, lockEnd, C(Line));
    }

    // 2-3) 머리 윤곽 채우기: 줄마다 nearLeft 의 왼쪽 끝부터 비어 있는 곳을 검은 머리로 (바깥 1픽셀 테두리, 그 안 1픽셀 그늘)
    int y0 = nearLeft[0];
    var fill = new bool[W, H];
    for (int i = 2; i < nearLeft.Length; i++) {
      int y = y0 + i - 2, L = nearLeft[i];
      for (int x = L; x <= nearLeft[1]; x++)
        if (o.GetPixel(x, y).A == 0) { o.SetPixel(x, y, C(Hair)); fill[x, y] = true; }
    }
    for (int y = 0; y < H; y++)
      for (int x = 0; x < W; x++) {
        if (!fill[x, y]) continue;
        bool edge = x == 0 || o.GetPixel(x - 1, y).A == 0 || o.GetPixel(x, y - 1).A == 0 || o.GetPixel(x, y + 1).A == 0;
        if (edge) { o.SetPixel(x, y, C(Line)); continue; }
        bool near = o.GetPixel(x - 2, y).A == 0 || o.GetPixel(x, y - 2).A == 0;
        if (near) o.SetPixel(x, y, C(Dark));
      }

    // 3) 눈 색: 가까운 눈 빨강 → 파랑, 먼 눈 파랑 → 빨강
    Recolor(o, eyeNear, new[] { 0x7F2636, 0xEA3F53 }, new[] { 0x444FAF, Lav });
    Recolor(o, eyeFar, new[] { 0x444FAF, Lav }, new[] { 0x7F2636, 0xEA3F53 });
    // 눈물점
    for (int y = moleOld[2]; y <= moleOld[3]; y++)
      for (int x = moleOld[0]; x <= moleOld[1]; x++)
        if (Rgb(o.GetPixel(x, y)) == 0x65647B) o.SetPixel(x, y, C(0xF6BDD3));
    for (int i = 0; i + 1 < moleNew.Length; i += 2) o.SetPixel(moleNew[i], moleNew[i + 1], C(0x65647B));

    // 4-1) 먼 쪽 옆머리 (얼굴 옆으로 내려오는 가닥): 어두운 머리 → 얼굴 쪽 1줄 흰색, 나머지 라벤더
    for (int y = farLock[2]; y <= farLock[3]; y++) {
      bool first = true;
      for (int x = farLock[0]; x <= farLock[1]; x++) {
        var c = o.GetPixel(x, y); int v = Rgb(c);
        if (c.A == 0 || Skinish(c) || v == Line) continue;
        if (!In(v, Dark, 0x131422, Hair)) continue;
        bool nextLine = x + 1 < W && (o.GetPixel(x + 1, y).A == 0 || Rgb(o.GetPixel(x + 1, y)) == Line);
        bool open = o.GetPixel(x - 1, y).A == 0 || o.GetPixel(x, y + 1).A == 0;   // 얼굴에 안 붙은 왼쪽 끝·아래 끝 = 테두리
        o.SetPixel(x, y, C(open ? Line : first ? White : nextLine ? Lav3 : Lav));
        if (!open) first = false;
      }
    }
    // 4-2) 먼 쪽 앞머리 흰 가닥: 줄마다 (x0, x1)
    for (int i = 1; i + 1 < streak.Length; i += 2) {
      int y = streak[0] + (i - 1) / 2;
      for (int x = streak[i]; x <= streak[i + 1]; x++)
        if (In(Rgb(o.GetPixel(x, y)), Dark, Hair, 0x131422, Hi)) o.SetPixel(x, y, C(White));
    }

    // 5) 묶은 머리 + 나비 리본 (기본 그림 그대로, 살색 빼고): 비어 있는 곳에만 → 머리·몸 뒤
    for (int y = pony[2]; y <= pony[3]; y++)
      for (int x = pony[0]; x <= pony[1]; x++) {
        var c = s.GetPixel(x, y);
        if (c.A == 0 || Skinish(c) || Rgb(c) == White) continue;
        if (x < pony[4] && !Ribbon(c)) continue;   // 기본 그림의 앞쪽 옆머리는 빼고 묶은 머리만
        int nx = x + ponyDx, ny = y + ponyDy;
        if (nx < 0 || nx >= W || ny < 0 || ny >= H || o.GetPixel(nx, ny).A > 0) continue;
        o.SetPixel(nx, ny, c);
      }

    o.Save(dst, ImageFormat.Png);
    o.Dispose(); s.Dispose();
  }

  static void Recolor(Bitmap o, int[] box, int[] from, int[] to) {
    for (int y = box[2]; y <= box[3]; y++)
      for (int x = box[0]; x <= box[1]; x++) {
        int k = Array.IndexOf(from, Rgb(o.GetPixel(x, y)));
        if (k >= 0) o.SetPixel(x, y, C(to[k]));
      }
  }
}
'@
$art = Join-Path (Get-Location) 'Assets\Resources\Art\Hero'
[HeroSeMaker]::Make("$art\south-west.png", "$art\south-east.png",
  # 가까운 쪽 머리 윤곽: 첫 줄, 지우고 채울 오른쪽 끝 열, 줄마다 왼쪽 끝
  @(8, 25,  34, 31, 29, 28, 27, 26, 25, 24, 23, 22, 22, 21, 21, 20, 20, 20, 19, 19, 19, 19, 19, 19, 19, 19, 19, 19, 19, 19, 19, 19, 20, 20, 21, 21, 22),
  @(20, 27, 41, 53),          # 귀 상자
  @(26, 37, 10, 66, 40, 20), 64,  # 가까운 쪽 옆머리 상자 (x0,x1,y0,y1, 위쪽 줄은 x1 대신 40 까지, 그 줄 끝), 끝 줄
  @(34, 44, 43, 49),          # 가까운 눈 (빨강 → 파랑)
  @(53, 63, 40, 46),          # 먼 눈 (파랑 → 빨강)
  @(35, 41, 50, 54), @(58, 48),  # 눈물점 지울 상자, 새 자리
  @(58, 70, 41, 62),          # 먼 쪽 옆머리 상자
  @(12, 55,56, 57,58, 58,59, 59,60, 60,61, 61,62, 62,63, 62,63, 63,64, 63,64, 64,65, 64,65, 65,66, 65,66, 66,67, 66,67, 66,67, 66,67, 67,68, 67,68, 67,68, 67,68, 67,68, 67,68, 67,68, 67,68),  # 흰 가닥: 첫 줄, 줄마다 (x0,x1)
  @(54, 73, 2, 76, 57), 6, -2)  # 묶은 머리·리본 (기본 그림 상자, 리본이 아닌 머리는 이 열부터), 옮김
'south-east.png'
