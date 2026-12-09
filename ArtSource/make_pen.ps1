# 라코코가 화요일마다 맞는 마운자로 펜 주사 그림 (Hero/mounjaro.png, 주인공 도트 = 64 PPU). 글씨는 없음.
# 손에 쥐고 배에 대는 모습이라 세워서 그림: 위 = 보라 버튼, 가운데 = 흰 몸통, 아래 = 투명 창 + 진회색 바닥(배에 닿는 쪽).
# 실행 (PowerShell, 프로젝트 폴더에서): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\make_pen.ps1)))
Add-Type -AssemblyName System.Drawing
$rows = @(
  '.####.',
  '#LPPP#',
  '#MPPP#',
  '######',
  '#abbg#',
  '#abbg#',
  '#abbg#',
  '#abbg#',
  '#cssk#',
  '#cssk#',
  '#xddx#',
  '#xxxx#',
  '.####.'
)
$pal = @{
  '#' = '2A263A'   # 테두리
  'L' = 'A86FD6'; 'P' = '7B3FA0'; 'M' = '9A5CC0'   # 보라 버튼
  'a' = 'FFFFFF'; 'b' = 'EEEEF2'; 'g' = 'C4C6D0'   # 흰 몸통 (왼쪽 밝게, 오른쪽 그늘)
  'c' = 'E6ECF2'; 's' = 'C3CDD8'; 'k' = '9AA3AE'   # 투명 창
  'x' = '3E3E46'; 'd' = '57575F'                   # 진회색 바닥
}
$b = New-Object System.Drawing.Bitmap $rows[0].Length, $rows.Count, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
for ($y = 0; $y -lt $rows.Count; $y++) {
  for ($x = 0; $x -lt $rows[$y].Length; $x++) {
    $k = [string]$rows[$y][$x]
    if ($k -eq '.') { continue }
    $b.SetPixel($x, $y, [System.Drawing.ColorTranslator]::FromHtml('#' + $pal[$k]))
  }
}
$out = Join-Path (Get-Location) 'Assets\Resources\Art\Hero\mounjaro.png'
$b.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
$b.Dispose()
"saved $out ($($rows[0].Length)x$($rows.Count))"
