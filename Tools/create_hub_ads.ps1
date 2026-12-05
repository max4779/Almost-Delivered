# Original in-world billboards. Requires only Windows System.Drawing.
Add-Type -AssemblyName System.Drawing

$outDir = Join-Path $PSScriptRoot '..\Assets\AlmostDelivered\Resources\Hub'
New-Item -ItemType Directory -Path $outDir -Force | Out-Null

function Ink([int]$r, [int]$g, [int]$b, [int]$a = 255) {
    [System.Drawing.Color]::FromArgb($a, $r, $g, $b)
}
function FillRect($g, [float]$x, [float]$y, [float]$w, [float]$h, $color) {
    $brush = [System.Drawing.SolidBrush]::new($color)
    $g.FillRectangle($brush, $x, $y, $w, $h)
    $brush.Dispose()
}
function FillEllipse($g, [float]$x, [float]$y, [float]$w, [float]$h, $color) {
    $brush = [System.Drawing.SolidBrush]::new($color)
    $g.FillEllipse($brush, $x, $y, $w, $h)
    $brush.Dispose()
}
function FillRound($g, [float]$x, [float]$y, [float]$w, [float]$h, [float]$radius, $color) {
    $path = [System.Drawing.Drawing2D.GraphicsPath]::new()
    $d = $radius * 2
    $path.AddArc($x, $y, $d, $d, 180, 90)
    $path.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $path.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $path.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    $brush = [System.Drawing.SolidBrush]::new($color)
    $g.FillPath($brush, $path)
    $brush.Dispose()
    $path.Dispose()
}
function DrawText($g, [string]$text, [float]$x, [float]$y, [float]$size, $color, [string]$family = 'Arial', [bool]$bold = $true) {
    $style = if ($bold) { [System.Drawing.FontStyle]::Bold } else { [System.Drawing.FontStyle]::Regular }
    $font = [System.Drawing.Font]::new($family, $size, $style, [System.Drawing.GraphicsUnit]::Pixel)
    $brush = [System.Drawing.SolidBrush]::new($color)
    $g.DrawString($text, $font, $brush, $x, $y)
    $brush.Dispose()
    $font.Dispose()
}
function DrawJelly($g, [int]$x, [int]$y, $body, $hat, [bool]$wave = $false) {
    FillEllipse $g ($x - 16) ($y + 272) 275 34 (Ink 30 32 58 72)
    FillRound $g $x $y 220 274 58 $body
    FillRound $g ($x + 16) ($y + 18) 188 170 45 (Ink 255 255 255 42)
    FillEllipse $g ($x + 45) ($y + 107) 24 31 (Ink 37 37 65)
    FillEllipse $g ($x + 147) ($y + 107) 24 31 (Ink 37 37 65)
    $pen = [System.Drawing.Pen]::new((Ink 37 37 65), 6)
    $g.DrawArc($pen, ($x + 66), ($y + 127), 86, 50, 15, 150)
    $pen.Dispose()
    FillRound $g ($x + 27) ($y - 26) 170 39 14 $hat
    FillRect $g ($x + 6) ($y + 5) 210 18 $hat
    FillRound $g ($x + 57) ($y + 178) 104 55 13 (Ink 252 225 121)
    FillRound $g ($x - 33) ($y + 167) 43 95 17 $body
    if ($wave) {
        FillRound $g ($x + 208) ($y + 37) 39 107 17 $body
        FillEllipse $g ($x + 206) ($y + 18) 47 47 $body
    } else {
        FillRound $g ($x + 209) ($y + 158) 41 105 17 $body
    }
}
function DrawBurst($g, $color) {
    $pen = [System.Drawing.Pen]::new($color, 4)
    foreach ($i in 0..11) {
        $angle = $i * [Math]::PI / 6
        $x1 = 803 + [Math]::Cos($angle) * 179
        $y1 = 248 + [Math]::Sin($angle) * 179
        $x2 = 803 + [Math]::Cos($angle) * 235
        $y2 = 248 + [Math]::Sin($angle) * 235
        $g.DrawLine($pen, [float]$x1, [float]$y1, [float]$x2, [float]$y2)
    }
    $pen.Dispose()
}
function NewPoster([string]$file, [int]$variant) {
    $bitmap = [System.Drawing.Bitmap]::new(1024, 512)
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    if ($variant -eq 1) {
        $g.Clear((Ink 246 212 88))
        FillEllipse $g 576 -100 620 610 (Ink 255 139 110)
        FillEllipse $g 651 -38 455 480 (Ink 255 185 123)
        DrawBurst $g (Ink 255 245 204)
        FillRect $g 0 0 1024 47 (Ink 53 52 79)
        DrawText $g 'YOKAN  /  CORPORATE CARE' 31 9 25 (Ink 255 246 214)
        DrawText $g 'WORK IS' 35 75 101 (Ink 53 52 79) 'Arial Black'
        DrawText $g 'SWEET.' 31 174 114 (Ink 241 74 93) 'Arial Black'
        FillRound $g 48 335 530 72 20 (Ink 255 248 220)
        DrawText $g 'SMILE. SHIP. REPEAT.' 67 347 38 (Ink 53 52 79) 'Arial Black'
        DrawJelly $g 716 131 (Ink 128 58 82) (Ink 80 221 205) $true
        FillRect $g 0 451 1024 61 (Ink 53 52 79)
        DrawText $g 'A HAPPIER SHIFT IS ALREADY SCHEDULED FOR YOU' 29 461 29 (Ink 255 246 214)
        DrawText $g '01' 965 463 27 (Ink 255 175 115)
    } else {
        $g.Clear((Ink 72 218 209))
        FillEllipse $g 578 -132 588 650 (Ink 130 242 206)
        FillEllipse $g 670 -58 430 448 (Ink 255 223 123)
        DrawBurst $g (Ink 255 250 211)
        FillRect $g 0 0 1024 47 (Ink 34 48 79)
        DrawText $g 'YOKAN  /  DELIVERY EXCELLENCE' 31 9 25 (Ink 255 250 221)
        DrawText $g 'DELIVERY' 32 71 103 (Ink 34 48 79) 'Arial Black'
        DrawText $g 'NEVER' 31 170 114 (Ink 249 74 91) 'Arial Black'
        DrawText $g 'STOPS.' 34 267 102 (Ink 34 48 79) 'Arial Black'
        DrawJelly $g 716 126 (Ink 163 72 92) (Ink 247 95 87) $false
        FillRect $g 0 451 1024 61 (Ink 34 48 79)
        DrawText $g 'A NEW CREW IS ALWAYS READY' 30 461 29 (Ink 255 250 221)
        DrawText $g '02' 963 463 27 (Ink 134 239 210)
    }
    $bitmap.Save((Join-Path $outDir $file), [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose()
    $bitmap.Dispose()
}

function NewSurface([string]$file, [bool]$floor) {
    $bitmap = [System.Drawing.Bitmap]::new(512, 512)
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $random = [System.Random]::new($(if ($floor) { 4779 } else { 7749 }))
    $g.Clear($(if ($floor) { Ink 130 136 132 } else { Ink 137 143 141 }))
    foreach ($edge in @(128, 256, 384)) {
        FillRect $g ($edge - 2) 0 4 512 (Ink 56 62 61 110)
        FillRect $g 0 ($edge - 2) 512 4 (Ink 56 62 61 110)
        FillRect $g ($edge + 2) 0 1 512 (Ink 134 139 135 50)
        FillRect $g 0 ($edge + 2) 512 1 (Ink 134 139 135 50)
    }
    foreach ($i in 1..65) {
        $x = $random.Next(0, 512)
        $y = $random.Next(0, 512)
        $width = $random.Next(12, 72)
        $height = $random.Next(5, 31)
        FillEllipse $g $x $y $width $height (Ink 38 51 50 ($random.Next(22, 65)))
    }
    foreach ($i in 1..350) {
        $x = $random.Next(0, 512)
        $y = $random.Next(0, 512)
        $width = $random.Next(2, 38)
        FillRect $g $x $y $width 1 (Ink 171 166 141 ($random.Next(10, 55)))
    }
    if (-not $floor) {
        foreach ($x in @(77, 241, 432)) {
            FillRect $g $x 0 3 512 (Ink 27 32 34 90)
            foreach ($y in @(27, 173, 298, 450)) {
                FillEllipse $g ($x - 5) $y 12 12 (Ink 27 32 34)
                FillEllipse $g ($x - 2) ($y + 3) 6 6 (Ink 103 108 106)
            }
        }
    }
    $bitmap.Save((Join-Path $outDir $file), [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose()
    $bitmap.Dispose()
}

NewPoster 'Ad_WorkIsSweet.png' 1
NewPoster 'Ad_DeliveryNeverStops.png' 2
NewSurface 'IndustrialFloor.png' $true
NewSurface 'IndustrialWall.png' $false
Write-Output "Created original hub ads and industrial surfaces in $outDir"
