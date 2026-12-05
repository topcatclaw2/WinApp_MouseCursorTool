param(
    [string] $SourcePath = (Join-Path $PSScriptRoot 'wireless-crosshair-source.png'),
    [string] $OutputPath = (Join-Path $PSScriptRoot 'wireless-crosshair.ico')
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing.Common

function New-IconImageBytes {
    param([System.Drawing.Bitmap] $Bitmap)

    $width = $Bitmap.Width
    $height = $Bitmap.Height
    $imageStream = [System.IO.MemoryStream]::new()
    $imageWriter = [System.IO.BinaryWriter]::new($imageStream)

    $imageWriter.Write([uint32] 40)
    $imageWriter.Write([int32] $width)
    $imageWriter.Write([int32] ($height * 2))
    $imageWriter.Write([uint16] 1)
    $imageWriter.Write([uint16] 32)
    $imageWriter.Write([uint32] 0)
    $imageWriter.Write([uint32] ($width * $height * 4))
    $imageWriter.Write([int32] 0)
    $imageWriter.Write([int32] 0)
    $imageWriter.Write([uint32] 0)
    $imageWriter.Write([uint32] 0)

    for ($y = $height - 1; $y -ge 0; $y--) {
        for ($x = 0; $x -lt $width; $x++) {
            $pixel = $Bitmap.GetPixel($x, $y)
            $imageWriter.Write([byte] $pixel.B)
            $imageWriter.Write([byte] $pixel.G)
            $imageWriter.Write([byte] $pixel.R)
            $imageWriter.Write([byte] $pixel.A)
        }
    }

    $maskStride = [int] ([Math]::Ceiling($width / 32.0) * 4)
    $imageWriter.Write([byte[]]::new($maskStride * $height))
    $imageWriter.Flush()
    $bytes = $imageStream.ToArray()
    $imageWriter.Dispose()
    $imageStream.Dispose()
    return ,$bytes
}

$source = [System.Drawing.Bitmap]::new($SourcePath)
$sizes = @(256, 128, 64, 48, 32, 24, 16)
$images = [System.Collections.Generic.List[object]]::new()

try {
    foreach ($size in $sizes) {
        $bitmap = [System.Drawing.Bitmap]::new(
            $size,
            $size,
            [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        $graphics.Clear([System.Drawing.Color]::Transparent)
        $graphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $graphics.DrawImage($source, 0, 0, $size, $size)
        $graphics.Dispose()

        $radius = $size * 0.205
        for ($y = 0; $y -lt $size; $y++) {
            for ($x = 0; $x -lt $size; $x++) {
                $nearestX = [Math]::Clamp($x + 0.5, $radius, $size - $radius)
                $nearestY = [Math]::Clamp($y + 0.5, $radius, $size - $radius)
                $distance = [Math]::Sqrt([Math]::Pow(($x + 0.5) - $nearestX, 2) + [Math]::Pow(($y + 0.5) - $nearestY, 2))
                $coverage = [Math]::Clamp($radius + 0.5 - $distance, 0.0, 1.0)
                $pixel = $bitmap.GetPixel($x, $y)
                $alpha = [int] [Math]::Round($pixel.A * $coverage)
                if ($alpha -ne $pixel.A) {
                    $bitmap.SetPixel($x, $y, [System.Drawing.Color]::FromArgb($alpha, $pixel.R, $pixel.G, $pixel.B))
                }
            }
        }

        $images.Add([pscustomobject]@{
            Size = $size
            Bytes = (New-IconImageBytes -Bitmap $bitmap)
        })
        $bitmap.Dispose()
    }

    $outputStream = [System.IO.File]::Create($OutputPath)
    $writer = [System.IO.BinaryWriter]::new($outputStream)
    $writer.Write([uint16] 0)
    $writer.Write([uint16] 1)
    $writer.Write([uint16] $images.Count)

    $offset = 6 + (16 * $images.Count)
    foreach ($image in $images) {
        $dimension = if ($image.Size -eq 256) { [byte] 0 } else { [byte] $image.Size }
        $writer.Write($dimension)
        $writer.Write($dimension)
        $writer.Write([byte] 0)
        $writer.Write([byte] 0)
        $writer.Write([uint16] 1)
        $writer.Write([uint16] 32)
        $writer.Write([uint32] $image.Bytes.Length)
        $writer.Write([uint32] $offset)
        $offset += $image.Bytes.Length
    }

    foreach ($image in $images) {
        $writer.Write([byte[]] $image.Bytes)
    }

    $writer.Flush()
    $writer.Dispose()
    $outputStream.Dispose()
    Write-Output "Created $OutputPath with sizes: $($sizes -join ', ')"
}
finally {
    $source.Dispose()
}
