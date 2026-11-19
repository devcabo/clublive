# Gera assets\clublive.ico (16/32/48/256 px, PNG dentro do ICO)
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'assets\clublive.ico'

function New-RoundRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = [Math]::Min($r * 2, [Math]::Min($w, $h))
    $p.AddArc($x, $y, $d, $d, 180, 90); $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90); $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure(); return $p
}

$pngs = @()
foreach ($s in 16, 32, 48, 256) {
    $bmp = New-Object System.Drawing.Bitmap $s, $s
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.Clear([System.Drawing.Color]::Transparent)
    $bg = New-RoundRect 0 0 ($s - 1) ($s - 1) ($s * 0.26)
    $g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(88, 101, 242))), $bg)
    $x = $s * 0.16; $y = $s * 0.16; $w = $s * 0.68
    $pen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), ([Math]::Max(1.4, $w / 9))
    $pen.LineJoin = 'Round'; $pen.StartCap = 'Round'; $pen.EndCap = 'Round'
    $g.DrawPath($pen, (New-RoundRect ($x + $w * 0.06) ($y + $w * 0.14) ($w * 0.88) ($w * 0.58) ($w * 0.1)))
    $g.DrawLine($pen, $x + $w * 0.5, $y + $w * 0.72, $x + $w * 0.5, $y + $w * 0.86)
    $g.DrawLine($pen, $x + $w * 0.3, $y + $w * 0.88, $x + $w * 0.7, $y + $w * 0.88)
    $tri = [System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF ($x + $w * 0.41), ($y + $w * 0.29)),
        (New-Object System.Drawing.PointF ($x + $w * 0.65), ($y + $w * 0.43)),
        (New-Object System.Drawing.PointF ($x + $w * 0.41), ($y + $w * 0.57)))
    $g.FillPolygon([System.Drawing.Brushes]::White, $tri)
    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    $pngs += , @($s, $ms.ToArray())
}

$fs = New-Object System.IO.MemoryStream
$bw = New-Object System.IO.BinaryWriter $fs
$bw.Write([UInt16]0); $bw.Write([UInt16]1); $bw.Write([UInt16]$pngs.Count)
$offset = 6 + 16 * $pngs.Count
foreach ($p in $pngs) {
    $s = $p[0]; $data = $p[1]
    $bw.Write([byte]($(if ($s -ge 256) { 0 } else { $s }))); $bw.Write([byte]($(if ($s -ge 256) { 0 } else { $s })))
    $bw.Write([byte]0); $bw.Write([byte]0); $bw.Write([UInt16]1); $bw.Write([UInt16]32)
    $bw.Write([UInt32]$data.Length); $bw.Write([UInt32]$offset); $offset += $data.Length
}
foreach ($p in $pngs) { $bw.Write([byte[]]$p[1]) }
$bw.Flush()
New-Item -ItemType Directory -Force (Split-Path $out) | Out-Null
[IO.File]::WriteAllBytes($out, $fs.ToArray())
Write-Host "Icone gerado: $out"
