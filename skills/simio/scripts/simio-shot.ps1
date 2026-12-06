param(
    [string]$OutFile = "$env:TEMP\simio-shot.png",
    [switch]$NoFocus
)
# Trae Simio al frente y captura la pantalla completa. Solo lectura: no toca el modelo.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public class SimioShot {
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
  [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool f);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int n);
}
"@

$p = Get-Process Simio -ErrorAction SilentlyContinue
if (-not $p) { throw 'Simio no esta corriendo' }
$h = $p.MainWindowHandle

if (-not $NoFocus) {
    $fg = [SimioShot]::GetForegroundWindow()
    $t1 = 0; $t2 = 0
    [SimioShot]::GetWindowThreadProcessId($fg, [ref]$t1) | Out-Null
    [SimioShot]::GetWindowThreadProcessId($h, [ref]$t2) | Out-Null
    [SimioShot]::AttachThreadInput($t1, $t2, $true) | Out-Null
    [SimioShot]::BringWindowToTop($h) | Out-Null
    [SimioShot]::SetForegroundWindow($h) | Out-Null
    [SimioShot]::AttachThreadInput($t1, $t2, $false) | Out-Null
    Start-Sleep -Milliseconds 600
}

$b = [System.Windows.Forms.SystemInformation]::VirtualScreen
$bmp = New-Object System.Drawing.Bitmap($b.Width, $b.Height)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.CopyFromScreen($b.X, $b.Y, 0, 0, $bmp.Size)
$bmp.Save($OutFile, [System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()

$p.Refresh()
[pscustomobject]@{
    Title = $p.MainWindowTitle
    Screenshot = $OutFile
    Size = "{0}x{1}" -f $b.Width, $b.Height
}
