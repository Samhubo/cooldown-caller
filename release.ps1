# Builds, tests and publishes a new version: release.ps1 1.1.0 "What changed"
param([Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version, [Parameter(Mandatory)][string]$Notes)
Set-Location $PSScriptRoot
function Assert-Ok($what) { if ($LASTEXITCODE -ne 0) { Write-Host "$what failed, stopped." -ForegroundColor Red; exit 1 } }

$file = Join-Path $PSScriptRoot 'Version.cs'
[IO.File]::WriteAllText($file, ([IO.File]::ReadAllText($file) -replace 'AssemblyVersion\("[^"]+"\)', "AssemblyVersion(`"$Version`")"))
cmd /c .\build.bat; Assert-Ok 'Build (close the app first if it is open)'
$test = Start-Process .\CooldownCaller.exe -ArgumentList '--selftest' -Wait -PassThru
if ($test.ExitCode -ne 0) { Write-Host 'Self-test failed, stopped.' -ForegroundColor Red; exit 1 }

$pack = Join-Path $env:TEMP "cooldown-caller-$Version\CooldownCaller"
$null = New-Item -ItemType Directory -Force $pack
Copy-Item CooldownCaller.exe, README.txt $pack
Compress-Archive $pack CooldownCaller.zip -Force

git add -A; Assert-Ok 'git add'
git diff --cached --quiet
if ($LASTEXITCODE -ne 0) { git commit -m "Release $Version"; Assert-Ok 'Commit' }
git push origin HEAD; Assert-Ok 'Push'
gh release create "v$Version" CooldownCaller.exe CooldownCaller.zip --title "Cooldown Caller $Version" --notes $Notes --target (git rev-parse HEAD); Assert-Ok 'Release'
