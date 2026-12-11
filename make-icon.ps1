Add-Type -AssemblyName System.Drawing
$asset=[IO.Path]::Combine($PSScriptRoot,'BlackCat.ico')
$sizes=@(16,24,32,48,64,128,256)
$data=@()
foreach($n in $sizes){
 $bmp=[Drawing.Bitmap]::new($n,$n)
 $g=[Drawing.Graphics]::FromImage($bmp)
 $g.SmoothingMode=[Drawing.Drawing2D.SmoothingMode]::AntiAlias
 $g.ScaleTransform($n/256.0,$n/256.0)
 $mint=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(203,244,217))
 $ink=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(19,30,26))
 $jade=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb(162,238,201))
 $g.FillEllipse($mint,4,4,248,248)
 $path=[Drawing.Drawing2D.GraphicsPath]::new()
 $path.AddBezier(51,144,49,119,46,92,54,59)
 $path.AddBezier(54,59,56,50,62,46,70,54)
 $path.AddBezier(70,54,84,65,96,78,104,86)
 $path.AddBezier(104,86,119,81,137,81,152,86)
 $path.AddBezier(152,86,163,74,177,61,189,53)
 $path.AddBezier(189,53,197,46,202,52,204,61)
 $path.AddBezier(204,61,210,86,208,117,205,146)
 $path.AddBezier(205,146,203,186,173,213,129,214)
 $path.AddBezier(129,214,82,213,54,186,51,144)
 $path.CloseFigure();$g.FillPath($ink,$path)
 $g.FillEllipse($jade,78,132,33,19)
 $g.FillEllipse($jade,145,132,33,19)
 $g.FillEllipse($ink,91,133,7,17)
 $g.FillEllipse($ink,158,133,7,17)
 $g.FillPolygon($jade,[Drawing.Point[]]@([Drawing.Point]::new(122,162),[Drawing.Point]::new(134,162),[Drawing.Point]::new(128,169)))
 $mem=[IO.MemoryStream]::new()
 $bmp.Save($mem,[Drawing.Imaging.ImageFormat]::Png)
 $data+=,($mem.ToArray())
 $mem.Dispose();$path.Dispose();$mint.Dispose();$ink.Dispose();$jade.Dispose();$g.Dispose();$bmp.Dispose()
}
$fs=[IO.File]::Create($asset)
$w=[IO.BinaryWriter]::new($fs)
try{
 $w.Write([uint16]0);$w.Write([uint16]1);$w.Write([uint16]$sizes.Count)
 $offset=6+16*$sizes.Count
 for($i=0;$i -lt $sizes.Count;$i++){
  $n=$sizes[$i]%256
  $w.Write([byte]$n);$w.Write([byte]$n);$w.Write([byte]0);$w.Write([byte]0)
  $w.Write([uint16]1);$w.Write([uint16]32);$w.Write([uint32]$data[$i].Length);$w.Write([uint32]$offset)
  $offset+=$data[$i].Length
 }
 foreach($payload in $data){$w.Write([byte[]]$payload)}
}finally{$w.Dispose();$fs.Dispose()}