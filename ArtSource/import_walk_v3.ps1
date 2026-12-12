# PixelLab 걷기 (Screenshots/pixellab_sample/v3/final19/{방향}/frame_00N.png, 136·132 캔버스) 를
# 게임 걷기 그림 Assets/Resources/Art/Hero/walk_{방향}_N.png (80x104) 로 잘라 넣습니다.
#  - 가로: 머리가 서 있는 그림({방향}.png)의 머리와 겹치는 자리 (걷기 그림은 머리 x가 모든 프레임에서 같아야 함: 다르면 좌우로 튐)
#  - 장 수는 방향마다 다름 (남동·남서 9장, 북동·북서 8장): 폴더에 있는 만큼 넣음
#  - 세로: 디딘 발이 서 있는 그림의 발 줄과 같은 자리. 앞으로 내딛는 발이 더 내려가서 아래로 4줄 더 큰 캔버스
#    (HeroSpriteSet.LoadFrames 가 늘어난 줄만큼 피벗을 올림)
# make_walk.ps1 을 다시 돌리면 이 4방향 걷기가 덮어써지니 그 뒤에 이걸 다시 돌릴 것.
# 실행 (PowerShell): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\import_walk_v3.ps1)))
Add-Type -AssemblyName System.Drawing
$root = if ($PSScriptRoot) { Split-Path $PSScriptRoot -Parent } else { (Get-Location).Path }
$src = Join-Path $root 'Screenshots/pixellab_sample/v3/final19'
$dst = Join-Path $root 'Assets/Resources/Art/Hero'
$W = 80; $H = 104
# 방향 = 잘라낼 왼쪽 위 (원본 좌표)
$crop = @{ 'south-west' = @(35, 15); 'south-east' = @(22, 15); 'north-east' = @(22, 17); 'north-west' = @(33, 20) }
foreach ($d in $crop.Keys) {
  $count = @(Get-ChildItem (Join-Path $src $d) -Filter frame_*.png).Count
  for ($k = 0; $k -lt $count; $k++) {
    $s = New-Object System.Drawing.Bitmap (Join-Path $src ("$d/frame_00{0}.png" -f $k))
    $o = New-Object System.Drawing.Bitmap $W, $H, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $lost = 0
    for ($y = 0; $y -lt $s.Height; $y++) { for ($x = 0; $x -lt $s.Width; $x++) {
      $c = $s.GetPixel($x, $y); if ($c.A -eq 0) { continue }
      $tx = $x - $crop[$d][0]; $ty = $y - $crop[$d][1]   # PowerShell 변수는 대소문자 구분 안 함: $X 로 쓰면 $x 를 덮어씀
      if ($tx -lt 0 -or $ty -lt 0 -or $tx -ge $W -or $ty -ge $H) { $lost++; continue }
      $o.SetPixel($tx, $ty, $c) } }
    if ($lost -gt 0) { Write-Warning "$d $k : 캔버스 밖으로 잘린 픽셀 $lost" }
    $o.Save((Join-Path $dst "walk_${d}_$k.png"), [System.Drawing.Imaging.ImageFormat]::Png)
    $s.Dispose(); $o.Dispose()
  }
}
"done: $dst"
