# Disegna l'icona di SizePlus in tutte le dimensioni e crea src\SizePlus.ico
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationCore, WindowsBase
$qui = Split-Path -Parent $MyInvocation.MyCommand.Path
function Get-Pennello($c) { New-Object Windows.Media.SolidColorBrush ([Windows.Media.ColorConverter]::ConvertFromString($c)) }
function Get-Penna($spessore) { $p = New-Object Windows.Media.Pen ((Get-Pennello '#FFFFFF'), $spessore); $p.StartLineCap = 'Round'; $p.EndLineCap = 'Round'; $p.LineJoin = 'Round'; $p }
$dim = 16, 20, 24, 32, 48, 64, 128, 256
$png = foreach ($n in $dim) {
    $v = New-Object Windows.Media.DrawingVisual
    $c = $v.RenderOpen()
    $c.PushTransform((New-Object Windows.Media.ScaleTransform ($n / 64), ($n / 64)))
    foreach ($r in @(@('#1B1B1A', 2, 2, 60, 60, 13), @('#F0B429', 9, 9, 23, 46, 4), @('#D2483D', 35, 9, 20, 15, 4), @('#25A163', 35, 27, 20, 28, 4))) {
        $c.DrawRoundedRectangle((Get-Pennello $r[0]), $null, (New-Object Windows.Rect $r[1], $r[2], $r[3], $r[4]), $r[5], $r[5])
    }
    $spesso = if ($n -le 24) { 5.5 } else { 5 }
    $s = [Windows.Media.Geometry]::Parse('M 27,25 C 26.5,21 24,19 20.5,19 C 16.5,19 14,21.5 14,25 C 14,33 27,31 27,39 C 27,42.5 24.500,45 20.500,45 C 17,45 14.500,43 14,39')
    $c.DrawGeometry($null, (Get-Penna $spesso), $s)
    $c.DrawGeometry($null, (Get-Penna 5), [Windows.Media.Geometry]::Parse('M 45,34 L 45,48 M 38,41 L 52,41'))
    $c.Pop(); $c.Close()
    $b = New-Object Windows.Media.Imaging.RenderTargetBitmap $n, $n, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32)
    $b.Render($v)
    if ($n -lt 256) {
        # Misure piccole in formato classico, leggibile anche dai programmi vecchi.
        $k = New-Object Windows.Media.Imaging.FormatConvertedBitmap $b, ([Windows.Media.PixelFormats]::Bgra32), $null, 0
        $riga = $n * 4; $px = New-Object byte[] ($riga * $n); $k.CopyPixels($px, $riga, 0)
        $m = New-Object IO.MemoryStream; $h = New-Object IO.BinaryWriter $m
        $h.Write([int]40); $h.Write([int]$n); $h.Write([int](2 * $n)); $h.Write([int16]1); $h.Write([int16]32)
        for ($j = 0; $j -lt 6; $j++) { $h.Write([int]0) }
        for ($y = $n - 1; $y -ge 0; $y--) { $h.Write($px, $y * $riga, $riga) }
        $h.Write((New-Object byte[] ([int][Math]::Ceiling($n / 32) * 4 * $n)))
        , $m.ToArray(); continue
    }
    $e = New-Object Windows.Media.Imaging.PngBitmapEncoder
    $e.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($b))
    $m = New-Object IO.MemoryStream; $e.Save($m)
    , $m.ToArray()
}
$f = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter $f
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$dim.Count)
$pos = 6 + 16 * $dim.Count
for ($i = 0; $i -lt $dim.Count; $i++) {
    $l = [byte]($dim[$i] % 256)
    $w.Write($l); $w.Write($l); $w.Write([byte]0); $w.Write([byte]0); $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$png[$i].Length); $w.Write([uint32]$pos); $pos += $png[$i].Length
}
foreach ($x in $png) { $w.Write([byte[]]$x) }
[IO.File]::WriteAllBytes("$qui\src\SizePlus.ico", $f.ToArray())
[IO.File]::WriteAllBytes("$qui\src\SizePlus.png", [byte[]]$png[$dim.Count - 1])
'Icona creata'
