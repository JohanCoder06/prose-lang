param(
    [string]$OutputDirectory = $PSScriptRoot
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-RoundedPath([float]$X, [float]$Y, [float]$Width, [float]$Height, [float]$Radius) {
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $diameter = [Math]::Min($Radius * 2, [Math]::Min($Width, $Height))
    $path.AddArc($X, $Y, $diameter, $diameter, 180, 90)
    $path.AddArc($X + $Width - $diameter, $Y, $diameter, $diameter, 270, 90)
    $path.AddArc($X + $Width - $diameter, $Y + $Height - $diameter, $diameter, $diameter, 0, 90)
    $path.AddArc($X, $Y + $Height - $diameter, $diameter, $diameter, 90, 90)
    $path.CloseFigure()
    return $path
}

function New-MasterIcon {
    $bitmap = [System.Drawing.Bitmap]::new(256, 256, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
    $graphics.Clear([System.Drawing.Color]::Transparent)

    $bounds = [System.Drawing.Rectangle]::new(5, 5, 246, 246)
    $background = [System.Drawing.Drawing2D.LinearGradientBrush]::new(
        $bounds,
        [System.Drawing.Color]::FromArgb(255, 17, 26, 53),
        [System.Drawing.Color]::FromArgb(255, 73, 56, 165),
        [System.Drawing.Drawing2D.LinearGradientMode]::ForwardDiagonal
    )
    $backgroundPath = New-RoundedPath 5 5 246 246 54
    $graphics.FillPath($background, $backgroundPath)

    $shadowPath = New-RoundedPath 65 38 156 190 5
    $shadowBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(50, 5, 10, 28))
    $graphics.TranslateTransform(0, 6)
    $graphics.FillPath($shadowBrush, $shadowPath)
    $graphics.ResetTransform()

    $pagePath = New-RoundedPath 64 30 156 190 5
    $pageBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 247, 248, 255))
    $graphics.FillPath($pageBrush, $pagePath)

    $fold = [System.Drawing.Point[]]@(
        [System.Drawing.Point]::new(155, 30),
        [System.Drawing.Point]::new(194, 69),
        [System.Drawing.Point]::new(155, 69)
    )
    $foldBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 223, 228, 255))
    $graphics.FillPolygon($foldBrush, $fold)

    $font = [System.Drawing.Font]::new('Segoe UI', 111, [System.Drawing.FontStyle]::Bold, [System.Drawing.GraphicsUnit]::Pixel)
    $letterBrush = [System.Drawing.SolidBrush]::new([System.Drawing.Color]::FromArgb(255, 32, 44, 84))
    $format = [System.Drawing.StringFormat]::new()
    $format.Alignment = [System.Drawing.StringAlignment]::Center
    $format.LineAlignment = [System.Drawing.StringAlignment]::Center
    $graphics.DrawString('P', $font, $letterBrush, [System.Drawing.RectangleF]::new(64, 51, 142, 112), $format)

    $accentPen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(255, 66, 193, 205), 8)
    $accentPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $accentPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $graphics.DrawLine($accentPen, 92, 176, 105, 186)
    $graphics.DrawLine($accentPen, 105, 186, 92, 196)

    $cursorPen = [System.Drawing.Pen]::new([System.Drawing.Color]::FromArgb(255, 108, 89, 212), 8)
    $cursorPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $cursorPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $graphics.DrawLine($cursorPen, 122, 196, 158, 196)

    $format.Dispose()
    $cursorPen.Dispose()
    $accentPen.Dispose()
    $letterBrush.Dispose()
    $font.Dispose()
    $foldBrush.Dispose()
    $pageBrush.Dispose()
    $shadowBrush.Dispose()
    $backgroundPath.Dispose()
    $pagePath.Dispose()
    $shadowPath.Dispose()
    $background.Dispose()
    $graphics.Dispose()
    return $bitmap
}

function Get-PngBytes([System.Drawing.Bitmap]$Master, [int]$Size) {
    $bitmap = [System.Drawing.Bitmap]::new($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $graphics.DrawImage($Master, [System.Drawing.Rectangle]::new(0, 0, $Size, $Size))
    $stream = [System.IO.MemoryStream]::new()
    $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $bytes = $stream.ToArray()
    $stream.Dispose()
    $graphics.Dispose()
    $bitmap.Dispose()
    return ,$bytes
}

$OutputDirectory = [System.IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null
$master = New-MasterIcon
try {
    $pngPath = Join-Path $OutputDirectory 'prose-icon.png'
    $master.Save($pngPath, [System.Drawing.Imaging.ImageFormat]::Png)

    $sizes = @(16, 24, 32, 48, 64, 128, 256)
    $images = [System.Collections.Generic.List[byte[]]]::new()
    foreach ($size in $sizes) {
        $images.Add((Get-PngBytes $master $size))
    }

    $iconPath = Join-Path $OutputDirectory 'prose.ico'
    $stream = [System.IO.File]::Open($iconPath, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
    $writer = [System.IO.BinaryWriter]::new($stream)
    try {
        $writer.Write([UInt16]0)
        $writer.Write([UInt16]1)
        $writer.Write([UInt16]$sizes.Count)
        $offset = 6 + (16 * $sizes.Count)
        for ($index = 0; $index -lt $sizes.Count; $index++) {
            $size = $sizes[$index]
            $dimension = if ($size -eq 256) { 0 } else { $size }
            $writer.Write([byte]$dimension)
            $writer.Write([byte]$dimension)
            $writer.Write([byte]0)
            $writer.Write([byte]0)
            $writer.Write([UInt16]1)
            $writer.Write([UInt16]32)
            $writer.Write([UInt32]$images[$index].Length)
            $writer.Write([UInt32]$offset)
            $offset += $images[$index].Length
        }
        foreach ($image in $images) {
            $writer.Write($image)
        }
    } finally {
        $writer.Dispose()
        $stream.Dispose()
    }
    Write-Host "Created $pngPath"
    Write-Host "Created $iconPath (16, 24, 32, 48, 64, 128, and 256 px)"
} finally {
    $master.Dispose()
}
