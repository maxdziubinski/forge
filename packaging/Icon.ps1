function Write-ForgeIcon([string]$Path,[string]$Edition) {
    Add-Type -AssemblyName System.Drawing
    $colours=@{Full='FFAD60';Monitor='51DBB7';Crypto='82AAFF';Network='65D9FF';Developer='BDA1FF';Files='FFD267';System='FF8698';Custom='C4E578'}
    $bmp=[Drawing.Bitmap]::new(128,128)
    $g=[Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode='AntiAlias'
    $g.Clear([Drawing.Color]::FromArgb(24,29,41))
    $accent=[Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#'+$colours[$Edition]))
    $g.FillPolygon($accent,[Drawing.Point[]]@('30,24','109,24','96,44','52,44','52,57','87,57','75,76','52,76','52,96','30,109'))
    $g.FillPolygon([Drawing.Brushes]::White,[Drawing.Point[]]@('79,88','101,88','91,105','69,105'))
    $stream=[IO.MemoryStream]::new()
    $bmp.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
    $writer=[IO.BinaryWriter]::new([IO.File]::Create($Path))
    $writer.Write([byte[]]@(0,0,1,0,1,0,128,128,0,0,1,0,32,0))
    $writer.Write([int]$stream.Length)
    $writer.Write([int]22)
    $writer.Write($stream.ToArray())
    $writer.Dispose();$g.Dispose();$bmp.Dispose();$stream.Dispose();$accent.Dispose()
}
