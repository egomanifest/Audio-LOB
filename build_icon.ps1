$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

$scriptFolder = Split-Path -Parent $MyInvocation.MyCommand.Path
$svgPath = Join-Path $scriptFolder 'Sprite-0001.svg'
$iconPath = Join-Path $scriptFolder 'AudioLOB.ico'
if (-not (Test-Path -LiteralPath $svgPath)) { throw "Missing source icon: $svgPath" }

[xml]$svg = Get-Content -LiteralPath $svgPath -Raw
$viewWidth = [double]$svg.DocumentElement.GetAttribute('width')
$viewHeight = [double]$svg.DocumentElement.GetAttribute('height')
$rectangles = @($svg.DocumentElement.ChildNodes | Where-Object { $_.LocalName -eq 'rect' })
if ($viewWidth -le 0 -or $viewHeight -le 0 -or $rectangles.Count -eq 0) { throw 'The source SVG does not contain a supported pixel grid.' }

$sizes = @(16, 32, 48, 64, 128, 256)
$frames = New-Object 'System.Collections.Generic.List[byte[]]'
foreach ($size in $sizes) {
    $bitmap = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
    try {
        $graphics.Clear([System.Drawing.Color]::Transparent)
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::None
        foreach ($rect in $rectangles) {
            $fill = $rect.GetAttribute('fill')
            if ([string]::IsNullOrWhiteSpace($fill) -or $fill -eq 'none') { continue }
            $x = [double]$rect.GetAttribute('x')
            $y = [double]$rect.GetAttribute('y')
            $width = [double]$rect.GetAttribute('width')
            $height = [double]$rect.GetAttribute('height')
            $left = [int][Math]::Round($x * $size / $viewWidth)
            $top = [int][Math]::Round($y * $size / $viewHeight)
            $drawWidth = [int][Math]::Round($width * $size / $viewWidth)
            $drawHeight = [int][Math]::Round($height * $size / $viewHeight)
            $brush = New-Object System.Drawing.SolidBrush([System.Drawing.ColorTranslator]::FromHtml($fill))
            try { $graphics.FillRectangle($brush, $left, $top, $drawWidth, $drawHeight) }
            finally { $brush.Dispose() }
        }
        $stream = New-Object System.IO.MemoryStream
        try { $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png); $frames.Add($stream.ToArray()) }
        finally { $stream.Dispose() }
    }
    finally { $graphics.Dispose(); $bitmap.Dispose() }
}

$file = [System.IO.File]::Open($iconPath, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
$writer = New-Object System.IO.BinaryWriter($file)
try {
    $writer.Write([UInt16]0); $writer.Write([UInt16]1); $writer.Write([UInt16]$sizes.Count)
    $offset = 6 + (16 * $sizes.Count)
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $dimension = if ($sizes[$i] -eq 256) { [byte]0 } else { [byte]$sizes[$i] }
        $writer.Write($dimension); $writer.Write($dimension); $writer.Write([byte]0); $writer.Write([byte]0)
        $writer.Write([UInt16]1); $writer.Write([UInt16]32); $writer.Write([UInt32]$frames[$i].Length); $writer.Write([UInt32]$offset)
        $offset += $frames[$i].Length
    }
    foreach ($frame in $frames) { $writer.Write($frame) }
}
finally { $writer.Dispose(); $file.Dispose() }
Write-Output "Created multi-size pixel icon: $iconPath"
