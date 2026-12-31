# Walks through docs/GUIDE.md on a real Windows desktop (CI runner) and saves a screenshot per step.
param(
    [Parameter(Mandatory)] [string] $Exe,
    [Parameter(Mandatory)] [string] $SamplePac,
    [Parameter(Mandatory)] [string] $OutDir
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices;
public static class W {
    public struct RECT { public int L, T, R, B; }
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int ht, bool repaint);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
}
'@

$OutDir = New-Item -ItemType Directory -Force $OutDir | Select-Object -ExpandProperty FullName
$Tool = Join-Path $env:USERPROFILE 'Desktop\PacSlotter'
New-Item -ItemType Directory -Force $Tool | Out-Null
Copy-Item $Exe (Join-Path $Tool 'PacSlotter.exe') -Force
Copy-Item $SamplePac (Join-Path $Tool 'ch79202_demo.pac') -Force
$Title = 'WWE 2K19 Pac Slotter'

function Wait-Window([scriptblock] $find) {
    for ($i = 0; $i -lt 60; $i++) { $h = & $find; if ($h -and $h -ne [IntPtr]::Zero) { return $h }; Start-Sleep -Milliseconds 500 }
    $s = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds   # full-screen debug shot; only uploaded as an artifact, never committed (run fails)
    $bmp = New-Object System.Drawing.Bitmap $s.Width, $s.Height
    [System.Drawing.Graphics]::FromImage($bmp).CopyFromScreen(0, 0, 0, 0, $bmp.Size)
    $bmp.Save((Join-Path $OutDir 'debug-fullscreen.png'), [System.Drawing.Imaging.ImageFormat]::Png)
    throw 'Window did not appear'
}

function Focus([IntPtr] $h, [int] $w, [int] $ht) {
    [W]::ShowWindow($h, 9) | Out-Null   # SW_RESTORE
    [W]::MoveWindow($h, 40, 40, $w, $ht, $true) | Out-Null
    [System.Windows.Forms.Cursor]::Position = New-Object System.Drawing.Point 2000, 2000   # keep the mouse (and tooltips) out of shots
    [W]::ShowWindow($h, 6) | Out-Null   # minimize + restore is the reliable way to bring another process's window to the front
    [W]::ShowWindow($h, 9) | Out-Null
    [W]::SetForegroundWindow($h) | Out-Null
    Start-Sleep -Milliseconds 800
}

function Shot([string] $name, [IntPtr] $h) {
    Start-Sleep -Milliseconds 800
    $r = New-Object W+RECT
    if ([W]::DwmGetWindowAttribute($h, 9, [ref] $r, 16) -ne 0) { [W]::GetWindowRect($h, [ref] $r) | Out-Null }   # 9 = visible frame, no shadow border
    $bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size)
    $bmp.Save((Join-Path $OutDir "$name.png"), [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    Write-Host "saved $name.png"
}

function Type-Keys([IntPtr] $h, [string] $keys) {
    [W]::SetForegroundWindow($h) | Out-Null
    [System.Windows.Forms.SendKeys]::SendWait($keys)
}

# conhost.exe forces the classic console window (the runner image defaults to Windows Terminal)
function Start-PacSlotter {
    Start-Process conhost.exe -ArgumentList "`"$(Join-Path $Tool 'PacSlotter.exe')`" `"$(Join-Path $Tool 'ch79202_demo.pac')`"" -WorkingDirectory $Tool -PassThru
}

function Explorer-Window {
    Start-Process explorer.exe $Tool
    Wait-Window {
        (New-Object -ComObject Shell.Application).Windows() |
            Where-Object { $_.Document.Folder.Self.Path -eq $Tool } |
            Select-Object -First 1 | ForEach-Object { [IntPtr] $_.HWND }
    }
}

# 1. The tool folder, before converting
$ex = Explorer-Window
Focus $ex 820 420
Shot '01-folder' $ex

# 2. "Drop" the pac on the exe (Explorer starts it with the pac path as its argument, same as this)
$p = Start-PacSlotter
$con = Wait-Window { [W]::FindWindow([NullString]::Value, $Title) }
Focus $con 900 420
Shot '02-slot-prompt' $con

Type-Keys $con '500'; Shot '03-slot-typed' $con
Type-Keys $con '{ENTER}1'; Shot '04-attire-typed' $con
Type-Keys $con '{ENTER}R'; Shot '05-kind-typed' $con
Type-Keys $con '{ENTER}'; Shot '06-done' $con
Type-Keys $con '{ENTER}'
$p.WaitForExit(10000) | Out-Null

$out = Join-Path $Tool 'ch50002.pac'
if (-not (Test-Path $out)) { throw "Expected output $out was not created" }

# 3. The converted file next to the exe
(New-Object -ComObject Shell.Application).Windows() | Where-Object { $_.Document.Folder.Self.Path -eq $Tool } | ForEach-Object { $_.Refresh() }
Focus $ex 820 420
Shot '07-output' $ex

# 4. Running it again for the same slot asks before overwriting
$p = Start-PacSlotter
$con = Wait-Window { [W]::FindWindow([NullString]::Value, $Title) }
Focus $con 900 420
Type-Keys $con '500{ENTER}1{ENTER}R{ENTER}'; Shot '08-overwrite-prompt' $con
Type-Keys $con 'N{ENTER}{ENTER}'
$p.WaitForExit(10000) | Out-Null
if (-not $p.HasExited) { $p.Kill(); throw 'PacSlotter did not exit' }
