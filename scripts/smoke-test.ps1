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

# 1. Happy path: only the 5 ID bytes change, output lands next to the exe.
& $tool $src 500 1 ring | Out-Host
Check ($LASTEXITCODE -eq 0) 'exit code 0'
$out = Join-Path $work 'ch50002.pac'
Check (Test-Path $out) 'ch50002.pac written next to the exe'
$a = [IO.File]::ReadAllBytes($src); $b = [IO.File]::ReadAllBytes($out)
$diff = @(0..($a.Length - 1) | Where-Object { $a[$_] -ne $b[$_] })
Check ($a.Length -eq $b.Length) 'same length'
Check (-join [char[]]$b[0x80C..0x813] -eq '00050002') 'ID bytes are 00050002'
Check (@($diff | Where-Object { $_ -lt 0x80F -or $_ -gt 0x813 }).Count -eq 0) 'nothing outside the ID changed'
Check ((Get-FileHash $src).Hash -eq $srcHash) 'original pac untouched'

# 2. Entrance attire 10 -> ch50094
& $tool $src 500 10 entrance | Out-Host
Check ($LASTEXITCODE -eq 0 -and (Test-Path (Join-Path $work 'ch50094.pac'))) 'entrance attire 10 -> ch50094.pac'

# 3. Bad input exits non-zero and writes nothing.
$before = @(Get-ChildItem $work).Count
& $tool $src 99 1 ring | Out-Host
Check ($LASTEXITCODE -ne 0) 'slot 99 rejected'
$notPac = Join-Path $work 'readme.txt'; Set-Content $notPac 'not a pac'
& $tool $notPac 500 1 ring | Out-Host
Check ($LASTEXITCODE -ne 0) 'non-pac rejected'
Check (@(Get-ChildItem $work).Count -eq $before + 1) 'no output or .tmp left behind'

if ($fails) { throw "$fails smoke check(s) failed" }
Write-Host "All smoke checks passed."
exit 0   # the last check leaves $LASTEXITCODE=1 on purpose; do not let the runner read it as failure
