# Captures a window by process name using PrintWindow with PW_RENDERFULLCONTENT.
# gdigrab-style desktop capture records whatever covers those pixels and returns black for
# GL-composited Skia windows; PrintWindow is occlusion-proof.
param(
    [string]$ProcessName = 'IdeaBoard.App',
    [string]$OutPath = 'window.png'
)

Add-Type -AssemblyName System.Drawing

Add-Type -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool PrintWindow(System.IntPtr hWnd, System.IntPtr hdcBlt, uint nFlags);

[System.Runtime.InteropServices.DllImport("user32.dll")]
public static extern bool GetWindowRect(System.IntPtr hWnd, out RECT lpRect);

public struct RECT { public int Left, Top, Right, Bottom; }
'@ -Name 'WinCap' -Namespace 'Native' -PassThru | Out-Null

$proc = Get-Process -Name $ProcessName -ErrorAction Stop | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $proc) { throw "No visible window for process '$ProcessName'." }

$hwnd = $proc.MainWindowHandle
$rect = New-Object Native.WinCap+RECT
if (-not [Native.WinCap]::GetWindowRect($hwnd, [ref]$rect)) { throw 'GetWindowRect failed.' }

$width = $rect.Right - $rect.Left
$height = $rect.Bottom - $rect.Top

$bitmap = New-Object System.Drawing.Bitmap($width, $height)
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$hdc = $graphics.GetHdc()
try {
    # 0x00000002 = PW_RENDERFULLCONTENT, required for GL-composited Skia surfaces.
    $ok = [Native.WinCap]::PrintWindow($hwnd, $hdc, 2)
}
finally {
    $graphics.ReleaseHdc($hdc)
}

$graphics.Dispose()

if (-not $ok) { $bitmap.Dispose(); throw 'PrintWindow failed.' }

$bitmap.Save($OutPath, [System.Drawing.Imaging.ImageFormat]::Png)
$bitmap.Dispose()
Write-Output "Captured ${width}x${height} to $OutPath"
