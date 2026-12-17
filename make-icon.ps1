# RdpPicker 아이콘 생성: 모니터 3개 나란히, 가운데(선택)만 강조. 실행: powershell -File make-icon.ps1
Add-Type -AssemblyName System.Drawing
$dir = $PSScriptRoot
function Draw([int]$s) {
    $bmp = New-Object Drawing.Bitmap $s, $s
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.Clear([Drawing.Color]::Transparent)
    $u = $s / 100.0
    $mons = @(@(4,30,28,38,$false), @(36,22,28,46,$true), @(68,30,28,38,$false))
    foreach ($m in $mons) {
        $x=$m[0]*$u; $y=$m[1]*$u; $w=$m[2]*$u; $h=$m[3]*$u; $sel=$m[4]
        $fill = if ($sel) { [Drawing.Color]::FromArgb(255,37,150,255) } else { [Drawing.Color]::FromArgb(255,96,108,128) }
        $edge = if ($sel) { [Drawing.Color]::FromArgb(255,255,255,255) } else { [Drawing.Color]::FromArgb(255,40,48,64) }
        $b = New-Object Drawing.SolidBrush $fill
        $p = New-Object Drawing.Pen $edge, ([Math]::Max(1.0, 3*$u))
        $g.FillRectangle($b, $x, $y, $w, $h); $g.DrawRectangle($p, $x, $y, $w, $h)
        $sb = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(255,40,48,64))
        $g.FillRectangle($sb, $x+$w*0.38, $y+$h, $w*0.24, 8*$u)       # 목
        $g.FillRectangle($sb, $x+$w*0.15, $y+$h+7*$u, $w*0.7, 5*$u)   # 받침
    }
    $g.Dispose(); return $bmp
}
$sizes = 16,32,48,256
$pngs = foreach ($s in $sizes) { $b = Draw $s; $ms = New-Object IO.MemoryStream; $b.Save($ms,[Drawing.Imaging.ImageFormat]::Png); ,$ms.ToArray(); if ($s -eq 256) { $b.Save("$dir\icon-preview.png",[Drawing.Imaging.ImageFormat]::Png) } }
$fs = [IO.File]::Create("$dir\RdpPicker.ico"); $w = New-Object IO.BinaryWriter $fs
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$off = 6 + 16*$sizes.Count
for ($i=0; $i -lt $sizes.Count; $i++) {
    $s=$sizes[$i]; $d = if ($s -ge 256) {0} else {$s}
    $w.Write([byte]$d); $w.Write([byte]$d); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$pngs[$i].Length); $w.Write([uint32]$off); $off += $pngs[$i].Length
}
foreach ($p in $pngs) { $w.Write($p) }
$w.Close()
