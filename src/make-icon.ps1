# Arma src\app.ico (256..16 px) a partir de dos PNG de 256x256:
#   -Full  : diseño completo (se usa de 32 px para arriba)
#   -Small : versión simplificada sin texto (16 y 24 px, donde el texto no se lee)
param([Parameter(Mandatory)][string]$Full, [Parameter(Mandatory)][string]$Small, [string]$Out = "$PSScriptRoot\app.ico")
Add-Type -AssemblyName System.Drawing

function Resize([string]$src, [int]$size) {
    $img = [Drawing.Image]::FromFile($src)
    $bmp = New-Object Drawing.Bitmap $size, $size, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'; $g.SmoothingMode = 'HighQuality'
    $g.Clear([Drawing.Color]::Transparent)
    $g.DrawImage($img, 0, 0, $size, $size)
    $g.Dispose(); $img.Dispose()
    $bmp
}

# Entrada en formato DIB de 32 bits (compatible con System.Drawing.Icon, que se usa en la bandeja)
function DibBytes([Drawing.Bitmap]$bmp) {
    $s = $bmp.Width; $ms = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $ms
    $w.Write([int]40); $w.Write([int]$s); $w.Write([int]($s * 2)); $w.Write([int16]1); $w.Write([int16]32)
    $w.Write([int]0); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0)
    for ($y = $s - 1; $y -ge 0; $y--) { for ($x = 0; $x -lt $s; $x++) { $c = $bmp.GetPixel($x, $y); $w.Write([byte]$c.B); $w.Write([byte]$c.G); $w.Write([byte]$c.R); $w.Write([byte]$c.A) } }
    $maskRow = [int]([Math]::Ceiling($s / 32.0) * 4)
    $w.Write((New-Object byte[] ($maskRow * $s)))
    $w.Flush(); $ms.ToArray()
}

$sizes = 256, 128, 64, 48, 32, 24, 16
$entries = foreach ($s in $sizes) {
    $bmp = Resize $(if ($s -le 24) { $Small } else { $Full }) $s
    if ($s -eq 256) { $ms = New-Object IO.MemoryStream; $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $data = $ms.ToArray() }
    else { $data = DibBytes $bmp }
    $bmp.Dispose()
    ,@($s, $data)
}

$fs = [IO.File]::Create($Out); $w = New-Object IO.BinaryWriter $fs
$w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$entries.Count)
$offset = 6 + 16 * $entries.Count
foreach ($e in $entries) {
    $s = $e[0]; $d = $e[1]; $b = if ($s -ge 256) { 0 } else { $s }
    $w.Write([byte]$b); $w.Write([byte]$b); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([int16]1); $w.Write([int16]32); $w.Write([int]$d.Length); $w.Write([int]$offset)
    $offset += $d.Length
}
foreach ($e in $entries) { $w.Write([byte[]]$e[1]) }
$w.Close()
Write-Host "OK -> $Out"
