$ErrorActionPreference = 'Stop'
Set-Location (Join-Path $PSScriptRoot '..')
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
dotnet test tests/DuoSound.Tests -c Release --logger "trx;LogFileName=core-windows.trx" --results-directory artifacts/test-results
if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
dotnet test tests/DuoSound.Windows.Tests -c Release --logger "trx;LogFileName=windows-interop.trx" --results-directory artifacts/test-results
if ($LASTEXITCODE -ne 0) { throw 'Windows interop tests failed' }
foreach ($rid in @('win-x64','win-arm64')) {
    dotnet publish src/DuoSound.App -c Release -r $rid --self-contained true -p:PublishSingleFile=false -p:PublishTrimmed=false -p:DebugType=None -o "artifacts/publish/$rid"
    if ($LASTEXITCODE -ne 0) { throw "Publish failed: $rid" }
    if (!(Test-Path "artifacts/publish/$rid/DuoSound.exe")) { throw "Missing executable: $rid" }
    Compress-Archive -Path "artifacts/publish/$rid/*" -DestinationPath "artifacts/DuoSound-Portable-$rid.zip" -Force
}
$iscc = Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6/ISCC.exe'
if (!(Test-Path $iscc)) { throw 'Inno Setup 6 is required on the Windows build host.' }
& $iscc installer/DuoSound.iss
if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed' }
$installer = 'artifacts/installer/DuoSound-Setup.exe'
if (!(Test-Path $installer)) { throw 'Installer missing' }
Get-FileHash $installer -Algorithm SHA256 | Format-List | Out-File artifacts/installer/SHA256.txt
