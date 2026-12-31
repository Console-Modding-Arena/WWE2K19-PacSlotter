# Walks through docs/GUIDE.md on a real Windows desktop (CI runner) and saves a screenshot per step.
param(
    [Parameter(Mandatory)] [string] $Exe,
    [Parameter(Mandatory)] [string] $SamplePac,
    [Parameter(Mandatory)] [string] $OutDir
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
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
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags);
    [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
    [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
    public struct POINT { public int X, Y; }
}
'@
$UIA = [System.Windows.Automation.AutomationElement]
$Scope = [System.Windows.Automation.TreeScope]

$OutDir = New-Item -ItemType Directory -Force $OutDir | Select-Object -ExpandProperty FullName
$Tool = Join-Path $env:USERPROFILE 'Desktop\PacSlotter'
New-Item -ItemType Directory -Force $Tool | Out-Null
$ToolExe = Join-Path $Tool 'PacSlotter.exe'
Copy-Item $Exe $ToolExe -Force
$Mod1 = Join-Path $Tool 'ch79202_demo.pac'
Copy-Item $SamplePac $Mod1 -Force
# A second demo mod with a different current ID (slot 733, attire 3, entrance), made with PacSlotter itself.
Start-Process $ToolExe -ArgumentList "`"$Mod1`" 733 3 entrance" -Wait -WorkingDirectory $Tool
$Mod2 = Join-Path $Tool 'ch73324_demo2.pac'
Move-Item (Join-Path $Tool 'ch73324.pac') $Mod2 -Force
$Title = 'WWE 2K19 Pac Slotter'

function Debug-Shot {
    $s = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds   # artifact only; the run fails so nothing is committed
    $bmp = New-Object System.Drawing.Bitmap $s.Width, $s.Height
    [System.Drawing.Graphics]::FromImage($bmp).CopyFromScreen(0, 0, 0, 0, $bmp.Size)
    $bmp.Save((Join-Path $OutDir 'debug-fullscreen.png'), [System.Drawing.Imaging.ImageFormat]::Png)
}

function Wait-For([scriptblock] $find, [string] $what) {
    for ($i = 0; $i -lt 60; $i++) { $r = & $find; if ($r) { return $r }; Start-Sleep -Milliseconds 500 }
    Debug-Shot
    throw "$what did not appear"
}

function Wait-Window([string] $title) {
    Wait-For { $h = [W]::FindWindow([NullString]::Value, $title); if ($h -ne [IntPtr]::Zero) { $h } } "Window '$title'"
}

function Focus([IntPtr] $h, [int] $w, [int] $ht) {
    [System.Windows.Forms.Cursor]::Position = New-Object System.Drawing.Point 2000, 2000   # keep the mouse (and tooltips) out of shots
    [W]::ShowWindow($h, 6) | Out-Null   # minimize + restore is the reliable way to bring another process's window to the front
    [W]::ShowWindow($h, 9) | Out-Null
    if ($w) { [W]::MoveWindow($h, 40, 30, $w, $ht, $true) | Out-Null }
    # topmost-then-not raises the window even when Windows refuses SetForegroundWindow to a background process
    [W]::SetWindowPos($h, [IntPtr](-1), 0, 0, 0, 0, 0x0003) | Out-Null   # HWND_TOPMOST, SWP_NOMOVE|SWP_NOSIZE
    [W]::SetWindowPos($h, [IntPtr](-2), 0, 0, 0, 0, 0x0003) | Out-Null   # HWND_NOTOPMOST
    [W]::SetForegroundWindow($h) | Out-Null
    Start-Sleep -Milliseconds 900
}

function Shot([string] $name, [IntPtr] $h, [IntPtr] $dialog = [IntPtr]::Zero) {
    Start-Sleep -Milliseconds 900
    $r = New-Object W+RECT
    if ([W]::DwmGetWindowAttribute($h, 9, [ref] $r, 16) -ne 0) { [W]::GetWindowRect($h, [ref] $r) | Out-Null }   # 9 = visible frame, no shadow border
    # refuse to save a shot of the wrong window: the window's center pixel must belong to it (or its owned dialog)
    $pt = New-Object W+POINT; $pt.X = [int](($r.L + $r.R) / 2); $pt.Y = [int](($r.T + $r.B) / 2)
    $top = [W]::GetAncestor([W]::WindowFromPoint($pt), 3)   # GA_ROOTOWNER
    if ($top -ne $h -and $top -ne $dialog) { Debug-Shot; throw "Screenshot '$name': the window is not on top" }
    $bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size)
    $bmp.Save((Join-Path $OutDir "$name.png"), [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    Write-Host "saved $name.png"
}

# UI Automation lookups by the AutomationIds set in MainWindow.axaml
function Ui([IntPtr] $h) { $UIA::FromHandle($h) }
function All-ById($root, [string] $id) {
    $cond = New-Object System.Windows.Automation.PropertyCondition ($UIA::AutomationIdProperty), $id
    @($root.FindAll($Scope::Descendants, $cond))
}
function Type-Into($element, [string] $text) {
    $element.SetFocus()
    Start-Sleep -Milliseconds 300
    [System.Windows.Forms.SendKeys]::SendWait($text)
}
function Click-Id($root, [string] $id) {
    (All-ById $root $id)[0].GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Start-App([string[]] $files) {
    $argv = $files | ForEach-Object { "`"$_`"" }
    $p = if ($argv) { Start-Process $ToolExe -ArgumentList $argv -WorkingDirectory $Tool -PassThru } else { Start-Process $ToolExe -WorkingDirectory $Tool -PassThru }
    $h = Wait-Window $Title
    if ($script:ex) { [W]::ShowWindow($script:ex, 6) | Out-Null }   # minimize Explorer while the app is shown
    Focus $h 900 600
    return @{ P = $p; H = $h }
}
function Stop-App($app) { if (-not $app.P.HasExited) { $app.P.CloseMainWindow() | Out-Null; if (-not $app.P.WaitForExit(5000)) { $app.P.Kill() } } }

function Explorer-Window {
    Start-Process explorer.exe $Tool
    Wait-For {
        (New-Object -ComObject Shell.Application).Windows() |
            Where-Object { $_.Document.Folder.Self.Path -eq $Tool } |
            Select-Object -First 1 | ForEach-Object { [IntPtr] $_.HWND }
    } 'Explorer window'
}
function Refresh-Explorer {
    (New-Object -ComObject Shell.Application).Windows() | Where-Object { $_.Document.Folder.Self.Path -eq $Tool } | ForEach-Object { $_.Refresh() }
}

# 1. The tool folder with two mods
$ex = Explorer-Window
Focus $ex 820 400
Shot '01-folder' $ex

# 2. Empty window: drop zone
$app = Start-App @()
Shot '02-window' $app.H
Stop-App $app

# 3. Two mods dropped (Explorer passes dropped files to the exe exactly like this)
$app = Start-App @($Mod1, $Mod2)
$root = Ui $app.H
$slots = Wait-For { $s = All-ById $root 'Slot'; if ($s.Count -ge 2) { , $s } } 'Slot boxes'
Shot '03-queued' $app.H

# 4. Slots typed
Type-Into $slots[0] '500'
Type-Into $slots[1] '610'
Shot '04-slots' $app.H

# 5. Convert
Click-Id $root 'Convert'
Wait-For { if ((Test-Path (Join-Path $Tool 'ch50002.pac')) -and (Test-Path (Join-Path $Tool 'ch61024.pac'))) { $true } } 'Converted files' | Out-Null
Shot '05-done' $app.H
Stop-App $app

# 6. The converted files next to the exe
Refresh-Explorer
Focus $ex 820 400
Shot '06-output' $ex

# 7. Same slot again: asks before replacing
$app = Start-App @($Mod1)
$root = Ui $app.H
Type-Into (Wait-For { $s = All-ById $root 'Slot'; if ($s.Count -ge 1) { $s[0] } } 'Slot box') '500'
Click-Id $root 'Convert'
$dlg = Wait-Window 'Replace file?'
Shot '07-overwrite' $app.H $dlg   # Avalonia dialogs aren't Win32-owned, so allow the dialog itself
[W]::SetForegroundWindow($dlg) | Out-Null
[System.Windows.Forms.SendKeys]::SendWait('{ESC}')   # Keep old file
Stop-App $app

# 8. A file that isn't a character pac is skipped with a note
$notPac = Join-Path $Tool 'readme.txt'
Set-Content $notPac 'not a pac'
$app = Start-App @($notPac, $Mod1)
Shot '08-skipped' $app.H
Stop-App $app
Remove-Item $notPac
