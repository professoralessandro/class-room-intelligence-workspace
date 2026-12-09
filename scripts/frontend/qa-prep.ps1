Set-Location 'D:\proj\private\Intelligence\class-room-Intelligence\class-room-intelligence-workspace\class-room-Intelligence-frontend'

# PNG 24x24 vermelho, gerado sem depender de base64 escrito a mao.
$bmp = [System.Drawing.Bitmap]::new(24, 24)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.Clear([System.Drawing.Color]::FromArgb(79, 70, 229))
$bmp.Save('qa-red.png', [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()

Get-Item 'qa-red.png' | Select-Object Name, Length
