# 침대에서 잘 때 주인공 머리 위에 덮을 "이불 부분"만 잘라낸 그림을 만듭니다.
# bed.png 에서 이불 접힌 선 (38,28)-(72,44) 아래쪽 픽셀만 남겨 bed_blanket.png 로 저장 (같은 크기, 같은 피벗).
# 침대 그림을 바꾸면 이 선과 WorldBuilder 의 BedPillow 좌표를 다시 맞춰야 합니다.
# 실행 (PowerShell): . ([scriptblock]::Create((Get-Content -Raw -Encoding UTF8 ArtSource\make_bed_blanket.ps1)))
Add-Type -AssemblyName System.Drawing
$art = "C:\Users\guny0\Desktop\유니티\PhotoIdle\Assets\Resources\Art"
$src = [System.Drawing.Bitmap]::FromFile("$art\bed.png")
$dst = New-Object System.Drawing.Bitmap $src.Width, $src.Height, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
for ($y = 0; $y -lt $src.Height; $y++) {
  for ($x = 0; $x -lt $src.Width; $x++) {
    $line = 28 + ($x - 38) * 16.0 / 34.0
    if ($y -ge $line) { $dst.SetPixel($x, $y, $src.GetPixel($x, $y)) }
  }
}
$src.Dispose()
$dst.Save("$art\bed_blanket.png", [System.Drawing.Imaging.ImageFormat]::Png); $dst.Dispose()
