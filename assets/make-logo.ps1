# Draws the logo (a monitor with a small chunky yellow 60 in the top right of its screen; just the number at tiny sizes) and writes logo.ico and logo.png.
Add-Type -AssemblyName System.Drawing

function Add-Round($path, $x, $y, $w, $h, $r) {
    $d = 2 * $r
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
}

function New-Logo([int]$size) {
    $bmp = New-Object Drawing.Bitmap $size, $size, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $s = $size / 64.0
    function Fill($x, $y, $w, $h, $r, $color) {
        $path = New-Object Drawing.Drawing2D.GraphicsPath
        Add-Round $path ($x * $s) ($y * $s) ($w * $s) ($h * $s) ($r * $s)
        $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml($color))), $path)
    }
    if ($size -lt 24) {
        Fill 0 0 64 64 10 '#141417'
        $cell = [math]::Floor($size / 7)
        $left = [math]::Floor(($size - 7 * $cell) / 2); $top = [math]::Floor(($size - 5 * $cell) / 2)
    } else {
        Fill 26 46 12 12 1 '#9AA1AE'
        Fill 15 55 34 6 3 '#D5DAE3'
        Fill 1 3 62 47 6 '#D5DAE3'
        Fill 5 7 54 39 3 '#141417'
        $cell = [math]::Max(2, [math]::Round(2.25 * $s)); $gap = [math]::Max(1, [math]::Round(3.5 * $s))
        $left = [math]::Floor(59 * $s) - $gap - 7 * $cell; $top = [math]::Ceiling(7 * $s) + $gap
    }
    # Whole pixels only, so the digits stay sharp at every size.
    $g.SmoothingMode = 'None'
    $g.PixelOffsetMode = 'Half'
    $yellow = New-Object Drawing.SolidBrush ([Drawing.ColorTranslator]::FromHtml('#FFE11A'))
    $rows = '### ###', '#   # #', '### # #', '# # # #', '### ###'
    for ($r = 0; $r -lt 5; $r++) { for ($c = 0; $c -lt 7; $c++) {
        if ($rows[$r][$c] -eq '#') { $g.FillRectangle($yellow, [int]($left + $c * $cell), [int]($top + $r * $cell), [int]$cell, [int]$cell) }
    } }
    $g.Dispose()
    return $bmp
}

function Get-Png($bmp) {
    $ms = New-Object IO.MemoryStream
    $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png)
    return , $ms.ToArray()
}

# Small sizes are stored as plain bitmaps, which every part of Windows can read. 256 is stored as PNG.
function Get-Dib($bmp) {
    $n = $bmp.Width
    $ms = New-Object IO.MemoryStream
    $w = New-Object IO.BinaryWriter $ms
    $w.Write([int]40); $w.Write([int]$n); $w.Write([int](2 * $n)); $w.Write([int16]1); $w.Write([int16]32)
    1..6 | ForEach-Object { $w.Write([int]0) }
    for ($y = $n - 1; $y -ge 0; $y--) { for ($x = 0; $x -lt $n; $x++) { $w.Write([int]$bmp.GetPixel($x, $y).ToArgb()) } }
    $w.Write((New-Object byte[] ([int]([math]::Ceiling($n / 32) * 4 * $n))))
    return , $ms.ToArray()
}

$images = foreach ($n in 16, 20, 24, 32, 48, 256) {
    $bmp = New-Logo $n
    [pscustomobject]@{ Size = $n; Data = $(if ($n -eq 256) { Get-Png $bmp } else { Get-Dib $bmp }) }
}
$file = New-Object IO.BinaryWriter ([IO.File]::Create("$PSScriptRoot\logo.ico"))
$file.Write([int16]0); $file.Write([int16]1); $file.Write([int16]$images.Count)
$offset = 6 + 16 * $images.Count
foreach ($i in $images) {
    $file.Write([byte]($i.Size % 256)); $file.Write([byte]($i.Size % 256)); $file.Write([int16]0)
    $file.Write([int16]1); $file.Write([int16]32); $file.Write([int]$i.Data.Length); $file.Write([int]$offset)
    $offset += $i.Data.Length
}
foreach ($i in $images) { $file.Write([byte[]]$i.Data) }
$file.Close()
(New-Logo 512).Save("$PSScriptRoot\logo.png", [Drawing.Imaging.ImageFormat]::Png)
