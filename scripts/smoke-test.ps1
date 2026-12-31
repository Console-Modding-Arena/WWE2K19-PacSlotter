# End-to-end check of the published PacSlotter.exe on Windows. Fails the CI run on any mismatch.
param(
    [Parameter(Mandatory)] [string] $Exe,
    [Parameter(Mandatory)] [string] $SamplePac
)
$ErrorActionPreference = 'Stop'
$work = Join-Path $env:RUNNER_TEMP 'smoke test ü'   # space + non-ASCII on purpose
New-Item -ItemType Directory -Force $work | Out-Null
$tool = Join-Path $work 'PacSlotter.exe'
Copy-Item $Exe $tool -Force
$src = Join-Path $work 'my mod.pac'
Copy-Item $SamplePac $src -Force
$srcHash = (Get-FileHash $src).Hash
$fails = 0
function Check([bool] $ok, [string] $what) {
    if ($ok) { Write-Host "PASS $what" } else { Write-Host "FAIL $what"; $script:fails++ }
}

# PacSlotter is a GUI exe; scripted runs must be waited on explicitly to get the exit code.
function Run([string[]] $argv) {
    $quoted = $argv | ForEach-Object { '"' + $_ + '"' }
    $o = Join-Path $env:RUNNER_TEMP 'out.txt'; $e = Join-Path $env:RUNNER_TEMP 'err.txt'
    $p = Start-Process $tool -ArgumentList $quoted -Wait -PassThru -NoNewWindow -RedirectStandardOutput $o -RedirectStandardError $e
    Get-Content $o, $e | Out-Host
    return $p.ExitCode
}

# 1. Happy path: only the 5 ID bytes change, output lands next to the exe.
Check ((Run $src, 500, 1, ring) -eq 0) 'exit code 0'
$out = Join-Path $work 'ch50002.pac'
Check (Test-Path $out) 'ch50002.pac written next to the exe'
$a = [IO.File]::ReadAllBytes($src); $b = [IO.File]::ReadAllBytes($out)
$diff = @(0..($a.Length - 1) | Where-Object { $a[$_] -ne $b[$_] })
Check ($a.Length -eq $b.Length) 'same length'
Check (-join [char[]]$b[0x80C..0x813] -eq '00050002') 'ID bytes are 00050002'
Check (@($diff | Where-Object { $_ -lt 0x80F -or $_ -gt 0x813 }).Count -eq 0) 'nothing outside the ID changed'
Check ((Get-FileHash $src).Hash -eq $srcHash) 'original pac untouched'

# 2. Entrance attire 10 -> ch50094
Check ((Run $src, 500, 10, entrance) -eq 0 -and (Test-Path (Join-Path $work 'ch50094.pac'))) 'entrance attire 10 -> ch50094.pac'

# 3. Scripted runs never overwrite: exit 2, file untouched.
$hash = (Get-FileHash $out).Hash
Check ((Run $src, 500, 1, ring) -eq 2) 'existing output -> exit 2 (skipped)'
Check ((Get-FileHash $out).Hash -eq $hash) 'existing output untouched'

# 4. Bad input exits 1 and writes nothing.
$before = @(Get-ChildItem $work).Count
Check ((Run $src, 99, 1, ring) -eq 1) 'slot 99 rejected'
$notPac = Join-Path $work 'readme.txt'; Set-Content $notPac 'not a pac'
Check ((Run $notPac, 500, 1, ring) -eq 1) 'non-pac rejected'
Check (@(Get-ChildItem $work).Count -eq $before + 1) 'no output or .tmp left behind'

# 5. The window starts (with a file "dropped" on the exe) and stays up: catches trimming/XAML breakage.
$gui = Start-Process $tool -ArgumentList "`"$src`"" -PassThru
Start-Sleep -Seconds 8
Check (-not $gui.HasExited) 'window starts and stays open'
if (-not $gui.HasExited) { $gui.Kill() } else { Write-Host "exit code $($gui.ExitCode)" }

if ($fails) { throw "$fails smoke check(s) failed" }
Write-Host "All smoke checks passed."
exit 0
