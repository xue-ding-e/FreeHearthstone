#requires -Version 7.4
# Reproduce the original four-point brass & sapphire mark used by the desktop's vector logo.
param([Parameter(Mandatory)][string]$Output)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing
$stream=[IO.File]::Open([IO.Path]::GetFullPath($Output),[IO.FileMode]::CreateNew)
$writer=[IO.BinaryWriter]::new($stream)
try {
    $sizes=16,20,24,32,40,48,64,128,256
    $writer.Write([uint16]0)
    $writer.Write([uint16]1)
    $writer.Write([uint16]$sizes.Count)
    $data=[Collections.Generic.List[byte[]]]::new()
    $offset=6+16*$sizes.Count
    foreach($size in $sizes){
        $bitmap=[Drawing.Bitmap]::new($size,$size,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $g=[Drawing.Graphics]::FromImage($bitmap)
        $png=[IO.MemoryStream]::new()
        try {
            $g.SmoothingMode=[Drawing.Drawing2D.SmoothingMode]::AntiAlias
            $g.ScaleTransform($size/64.0,$size/64.0)
            function Add-MarkedPolygon([string]$Hex,[int[]]$Numbers) {
                $fill=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($Hex))
                $points=[Collections.Generic.List[Drawing.Point]]::new()
                for ($n=0;$n -lt $Numbers.Count;$n+=2) { $points.Add([Drawing.Point]::new($Numbers[$n],$Numbers[$n+1])) }
                try {$g.FillPolygon($fill,$points.ToArray())}finally{$fill.Dispose()}
            }
            $g.Clear([Drawing.Color]::Transparent)
            Add-MarkedPolygon '#29130c' (32,0,45,19,64,32,45,45,32,64,19,45,0,32,19,19)
            Add-MarkedPolygon '#975125' (32,3,44,20,61,32,44,45,32,61,20,45,3,32,20,20)
            Add-MarkedPolygon '#ffd373' (32,3,43,20,60,31,42,41,32,57,21,42,4,31,21,20)
            Add-MarkedPolygon '#ffefac' (32,4,32,17,23,26,6,31,22,20)
            Add-MarkedPolygon '#133b71' (32,13,40,25,51,32,39,39,32,51,25,39,13,32,25,25)
            Add-MarkedPolygon '#3498ff' (32,15,39,26,49,32,32,34)
            Add-MarkedPolygon '#90efff' (32,15,32,33,15,32,26,26)
            Add-MarkedPolygon '#2169d0' (16,32,32,34,32,49,26,38)
            Add-MarkedPolygon '#f6ffff' (32,21,38,32,32,40,26,32)
            $bitmap.Save($png,[Drawing.Imaging.ImageFormat]::Png)
            $data.Add($png.ToArray())
            $writer.Write([byte]($size%256));$writer.Write([byte]($size%256))
            $writer.Write([uint16]0);$writer.Write([uint16]1);$writer.Write([uint16]32)
            $writer.Write([int]$png.Length);$writer.Write([int]$offset);$offset+=$png.Length
        }finally{$g.Dispose();$bitmap.Dispose();$png.Dispose()}
    }
    foreach($bytes in $data){$writer.Write([byte[]]$bytes)}
}finally{$writer.Dispose();$stream.Dispose()}
