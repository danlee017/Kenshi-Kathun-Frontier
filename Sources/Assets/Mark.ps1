using namespace System.Windows
using namespace System.Windows.Media
using namespace System.Windows.Media.Imaging
# Original orbital insignia. Vector coordinates in a 256-unit square.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore
Add-Type -AssemblyName WindowsBase
function Get-FrontierMarkImage([int]$Size) {
    $drawing=[DrawingVisual]::new()
    $ctx=$drawing.RenderOpen()
    $scale=$Size/256.0
    $ctx.PushTransform([ScaleTransform]::new($scale,$scale))
    function Write-Silhouette([string]$Color,[string]$Shape) {
        $brush=[SolidColorBrush]::new([ColorConverter]::ConvertFromString($Color))
        $ctx.DrawGeometry($brush,$null,[Geometry]::Parse($Shape))
    }
    $ink='#0B191E'
    Write-Silhouette $ink 'M 36,4 H 221 L 252,35 V 221 L 221,252 H 35 L 4,221 V 36 Z'
    Write-Silhouette '#EAC285' 'M 213,128 A 85,85 0 1 1 43,128 A 85,85 0 1 1 213,128 Z'
    if($Size -ge 32){
        Write-Silhouette '#CA894D' 'M 129,43 A 85,85 0 0 1 145,211 Q 199,173 182,115 Q 169,62 129,43 Z'
        Write-Silhouette '#FFE0A6' 'M 49,110 Q 69,47 145,46 Q 75,30 49,110 Z'
        Write-Silhouette '#F7E5BC' 'M 46,24 L 51,40 L 67,45 L 51,50 L 46,66 L 41,50 L 25,45 L 41,40 Z'
    }
    Write-Silhouette $ink 'M 29,171 Q 94,153 164,89 L 237,52 L 224,114 Q 144,184 40,212 Z'
    Write-Silhouette '#76DED3' 'M 12,201 Q 121,153 200,83 L 183,77 L 243,57 L 215,115 L 212,98 Q 120,180 12,201 Z'
    if($Size -le 24) { Write-Silhouette '#76DED3' 'M 12,201 L 172,102 L 240,60 L 198,117 Q 95,191 12,201 Z' }
    $ctx.Pop()
    $ctx.Close()
    $bmp=[RenderTargetBitmap]::new($Size,$Size,96,96,[PixelFormats]::Pbgra32)
    $bmp.Render($drawing)
    $png=[PngBitmapEncoder]::new()
    $png.Frames.Add([BitmapFrame]::Create($bmp))
    $ms=[IO.MemoryStream]::new()
    try { $png.Save($ms); return ,$ms.ToArray() } finally { $ms.Dispose() }
}
$sizes=@(16,20,24,32,40,48,64,96,128,256)
$images=@{}
$bytes=[IO.MemoryStream]::new()
$ico=[IO.BinaryWriter]::new($bytes)
try {
    $ico.Write([uint16]0); $ico.Write([uint16]1); $ico.Write([uint16]$sizes.Count)
    $offset=6+16*$sizes.Count
    foreach($size in $sizes){
        $images[$size]=Get-FrontierMarkImage $size
        $side=[byte]($size%256)
        $ico.Write($side);$ico.Write($side);$ico.Write([uint16]0)
        $ico.Write([uint16]1);$ico.Write([uint16]32)
        $ico.Write([int]$images[$size].Length);$ico.Write([int]$offset)
        $offset+=$images[$size].Length
    }
    foreach($size in $sizes){$ico.Write([byte[]]$images[$size])}
    [IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'Mark.png'),$images[128])
    [IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'Frontier.ico'),$bytes.ToArray())
} finally { $ico.Dispose();$bytes.Dispose() }
