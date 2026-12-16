<#
.SYNOPSIS
    Draws the POPPY lettering and poppy flower for the Poppy Seed's vial label:
    unity/S1ModAssets/Assets/Mods/DrugsPlus/Textures/DP_PoppySeedLabelOverlay.png (1024x1024, transparent).

    The mod builds the label at load time (Growing/PoppySeedLabel.cs) from the game's own coca seed label:
    recoloured to poppy red, "COCA" painted out, and this overlay laid on top. Only this overlay is ours, so no
    game pixels ship with the mod. Layout measured on the coca label (image coordinates, y down): band rows
    245-517, lettering around x 705-950, y 347-422, centred at x 827.
#>
param([string]$Out = (Join-Path (Split-Path $PSScriptRoot -Parent) 'unity\S1ModAssets\Assets\Mods\DrugsPlus\Textures\DP_PoppySeedLabelOverlay.png'))

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force (Split-Path $Out) | Out-Null

$size = 1024
$bmp = New-Object Drawing.Bitmap $size, $size, ([Drawing.Imaging.PixelFormat]::Format32bppArgb)
$g = [Drawing.Graphics]::FromImage($bmp)
$g.Clear([Drawing.Color]::Transparent)
$g.SmoothingMode = 'AntiAlias'
$g.TextRenderingHint = 'AntiAliasGridFit'
$g.InterpolationMode = 'HighQualityBicubic'

$centreX = 827
$outline = [Drawing.Color]::FromArgb(255, 110, 20, 24)   # the recoloured border (dark poppy red)

# --- poppy flower: four overlapping petals, a dark centre with a ring of stamens (like the weed labels' leaf)
$fx = $centreX; $fy = 322; $r = 34
$petal = [Drawing.Color]::FromArgb(255, 222, 46, 46)
$petalEdge = [Drawing.Color]::FromArgb(255, 122, 18, 22)
$penEdge = New-Object Drawing.Pen $petalEdge, 5
foreach ($a in 45, 135, 225, 315) {
    $rad = $a * [Math]::PI / 180
    $px = $fx + [Math]::Cos($rad) * $r * 0.62; $py = $fy + [Math]::Sin($rad) * $r * 0.62
    $g.FillEllipse((New-Object Drawing.SolidBrush $petal), [float]($px - $r * 0.78), [float]($py - $r * 0.78), [float]($r * 1.56), [float]($r * 1.56))
    $g.DrawEllipse($penEdge, [float]($px - $r * 0.78), [float]($py - $r * 0.78), [float]($r * 1.56), [float]($r * 1.56))
}
# petals overlap: draw a lighter inner fill again so the outline only shows outside
foreach ($a in 45, 135, 225, 315) {
    $rad = $a * [Math]::PI / 180
    $px = $fx + [Math]::Cos($rad) * $r * 0.62; $py = $fy + [Math]::Sin($rad) * $r * 0.62
    $g.FillEllipse((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(255, 236, 62, 58))), [float]($px - $r * 0.64), [float]($py - $r * 0.64), [float]($r * 1.28), [float]($r * 1.28))
}
$g.FillEllipse((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(255, 40, 22, 40))), [float]($fx - 15), [float]($fy - 15), 30, 30)
$stamen = New-Object Drawing.Pen ([Drawing.Color]::FromArgb(255, 30, 18, 30)), 3
for ($k = 0; $k -lt 12; $k++) {
    $rad = $k * 30 * [Math]::PI / 180
    $g.DrawLine($stamen, [float]($fx + [Math]::Cos($rad) * 14), [float]($fy + [Math]::Sin($rad) * 14), [float]($fx + [Math]::Cos($rad) * 21), [float]($fy + [Math]::Sin($rad) * 21))
}
$g.FillEllipse((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(255, 150, 160, 70))), [float]($fx - 6), [float]($fy - 6), 12, 12)

# --- POPPY: bold white letters with a thick dark-red outline, like the coca label's COCA
$family = @('Arial Black', 'Segoe UI Black', 'Arial') | Where-Object { (New-Object Drawing.FontFamily $_ -ErrorAction SilentlyContinue) } | Select-Object -First 1
$path = New-Object Drawing.Drawing2D.GraphicsPath
$format = New-Object Drawing.StringFormat
$format.Alignment = 'Center'; $format.LineAlignment = 'Center'
$path.AddString('POPPY', (New-Object Drawing.FontFamily $family), [int][Drawing.FontStyle]::Bold, 72, (New-Object Drawing.PointF $centreX, 418), $format)
$pen = New-Object Drawing.Pen $outline, 14
$pen.LineJoin = 'Round'
$g.DrawPath($pen, $path)
$g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::White)), $path)

$g.Dispose()
$bmp.Save($Out, [Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
Write-Host "Wrote $Out (font: $family)"
